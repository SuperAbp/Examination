using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.QuestionManagement.QuestionKnowledgePoints;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Local;

namespace SuperAbp.Exam.KnowledgePoints;

public class KnowledgePointManager(
    IKnowledgePointRepository knowledgePointRepository,
    IQuestionBankRepository questionBankRepository,
    IQuestionKnowledgePointRepository questionKnowledgePointRepository,
    ILocalEventBus localEventBus) : DomainService
{
    protected IKnowledgePointRepository KnowledgePointRepository => knowledgePointRepository;
    protected IQuestionBankRepository QuestionBankRepository => questionBankRepository;
    protected IQuestionKnowledgePointRepository QuestionKnowledgePointRepository => questionKnowledgePointRepository;

    public virtual async Task<KnowledgePoint> CreateAsync(Guid questionBankId, string name, Guid? parentId = null)
    {
        await QuestionBankRepository.GetAsync(questionBankId);

        string normalizedName = Check.NotNullOrWhiteSpace(name, nameof(name), KnowledgePointConsts.MaxNameLength).Trim();

        if (parentId.HasValue)
        {
            KnowledgePoint parent = await KnowledgePointRepository.GetAsync(parentId.Value);
            if (parent.QuestionBankId != questionBankId)
            {
                throw new BusinessException(ExamDomainErrorCodes.KnowledgePoints.ParentNotInSameQuestionBank);
            }
        }

        if (await KnowledgePointRepository.NameExistsAsync(questionBankId, parentId, normalizedName))
        {
            throw new BusinessException(ExamDomainErrorCodes.KnowledgePoints.NameAlreadyExists);
        }

        return new KnowledgePoint(GuidGenerator.Create(), questionBankId, normalizedName, parentId);
    }

    public virtual async Task UpdateAsync(KnowledgePoint knowledgePoint, string name, Guid? parentId)
    {
        string normalizedName = Check.NotNullOrWhiteSpace(name, nameof(name), KnowledgePointConsts.MaxNameLength).Trim();

        if (parentId.HasValue)
        {
            if (parentId.Value == knowledgePoint.Id)
            {
                throw new BusinessException(ExamDomainErrorCodes.KnowledgePoints.CircularReference);
            }

            KnowledgePoint parent = await KnowledgePointRepository.GetAsync(parentId.Value);
            if (parent.QuestionBankId != knowledgePoint.QuestionBankId)
            {
                throw new BusinessException(ExamDomainErrorCodes.KnowledgePoints.ParentNotInSameQuestionBank);
            }

            await CheckCircularReferenceAsync(knowledgePoint.Id, parent);
        }

        if (await KnowledgePointRepository.NameExistsAsync(knowledgePoint.QuestionBankId, parentId, normalizedName, excludeId: knowledgePoint.Id))
        {
            throw new BusinessException(ExamDomainErrorCodes.KnowledgePoints.NameAlreadyExists);
        }

        knowledgePoint.Name = normalizedName;
        knowledgePoint.ParentId = parentId;
    }

    protected virtual async Task CheckCircularReferenceAsync(Guid currentId, KnowledgePoint targetParent)
    {
        List<KnowledgePoint> bankKnowledgePoints = await KnowledgePointRepository.GetListAsync(questionBankId: targetParent.QuestionBankId);
        Dictionary<Guid, Guid?> parentMap = bankKnowledgePoints.ToDictionary(kp => kp.Id, kp => kp.ParentId);

        HashSet<Guid> visited = [currentId];
        Guid? ancestorId = targetParent.Id;
        while (ancestorId.HasValue)
        {
            if (!visited.Add(ancestorId.Value))
            {
                throw new BusinessException(ExamDomainErrorCodes.KnowledgePoints.CircularReference);
            }

            if (!parentMap.TryGetValue(ancestorId.Value, out ancestorId))
            {
                break;
            }
        }
    }

    public virtual async Task DeleteAsync(KnowledgePoint knowledgePoint)
    {
        if (await KnowledgePointRepository.HasChildrenAsync(knowledgePoint.Id))
        {
            throw new BusinessException(ExamDomainErrorCodes.KnowledgePoints.HasChildrenCannotDelete);
        }

        await DeleteSingleInternalAsync(knowledgePoint);
    }

    public virtual async Task DeleteByQuestionBankIdAsync(Guid questionBankId)
    {
        List<KnowledgePoint> knowledgePoints = await KnowledgePointRepository.GetListAsync(questionBankId: questionBankId);
        foreach (KnowledgePoint knowledgePoint in knowledgePoints)
        {
            await DeleteSingleInternalAsync(knowledgePoint);
        }
    }

    protected virtual async Task DeleteSingleInternalAsync(KnowledgePoint knowledgePoint)
    {
        await QuestionKnowledgePointRepository.DeleteByKnowledgePointIdAsync(knowledgePoint.Id);

        await localEventBus.PublishAsync(new KnowledgePointDeletedEvent
        {
            KnowledgePointId = knowledgePoint.Id,
            TenantId = knowledgePoint.TenantId
        });

        await KnowledgePointRepository.DeleteAsync(knowledgePoint);
    }
}