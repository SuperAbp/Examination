using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SuperAbp.Exam.KnowledgePoints;
using SuperAbp.Exam.QuestionManagement.QuestionKnowledgePoints;
using Volo.Abp;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Local;

namespace SuperAbp.Exam.QuestionManagement.Questions;

public class QuestionManager(
    IQuestionRepository questionRepository,
    IQuestionKnowledgePointRepository questionKnowledgePointRepository,
    IKnowledgePointRepository knowledgePointRepository,
    ILocalEventBus localEventBus) : DomainService
{
    protected IQuestionRepository QuestionRepository { get; } = questionRepository;

    protected IQuestionKnowledgePointRepository QuestionKnowledgePointRepository { get; } =
        questionKnowledgePointRepository;

    protected IKnowledgePointRepository KnowledgePointRepository { get; } = knowledgePointRepository;
    protected ILocalEventBus LocalEventBus { get; } = localEventBus;

    public virtual async Task<List<Guid>> GetKnowledgePointIdsAsync(Guid questionId)
    {
        List<QuestionKnowledgePoint> points = await QuestionKnowledgePointRepository.GetByQuestionIdAsync(questionId);
        return points.Select(p => p.KnowledgePointId).ToList();
    }

    public virtual async Task<List<KnowledgePoint>> GetKnowledgePointsAsync(Guid questionId)
    {
        return await KnowledgePointRepository.GetByQuestionIdAsync(questionId);
    }

    public virtual async Task<Question> CreateAsync(Guid questionBankId, QuestionType questionType, string content)
    {
        await CheckContentAsync(content);

        return new Question(GuidGenerator.Create(), questionBankId, questionType, content);
    }

    public virtual async Task ValidateKnowledgePointsAsync(Guid questionBankId, IEnumerable<Guid>? knowledgePointIds)
    {
        if (knowledgePointIds is null)
        {
            return;
        }

        List<Guid> targetIds = knowledgePointIds.Distinct().ToList();
        if (targetIds.Count == 0)
        {
            return;
        }

        List<KnowledgePoint> targetKnowledgePoints = await KnowledgePointRepository.GetListAsync(kp => targetIds.Contains(kp.Id));
        if (targetKnowledgePoints.Count != targetIds.Count || targetKnowledgePoints.Any(kp => kp.QuestionBankId != questionBankId))
        {
            throw new BusinessException(ExamDomainErrorCodes.Questions.KnowledgePointNotInQuestionBank);
        }
    }

    public virtual async Task SetKnowledgePointAsync(Question question, IEnumerable<Guid> knowledgePointIds)
    {
        List<Guid> targetIds = knowledgePointIds.Distinct().ToList();
        await ValidateKnowledgePointsAsync(question.QuestionBankId, targetIds);

        List<QuestionKnowledgePoint> knowledgePoints = await QuestionKnowledgePointRepository.GetByQuestionIdAsync(question.Id);
        List<Guid> currentKnowledgePointIds = knowledgePoints.Select(kp => kp.KnowledgePointId).ToList();
        List<QuestionKnowledgePoint> removeKnowledgePoints = knowledgePoints
            .Where(k => !targetIds.Contains(k.KnowledgePointId)).ToList();
        if (removeKnowledgePoints.Count > 0)
        {
            await QuestionKnowledgePointRepository.DeleteManyAsync(removeKnowledgePoints);
        }

        List<Guid> newIds = targetIds.Except(currentKnowledgePointIds).ToList();
        if (newIds.Count > 0)
        {
            List<QuestionKnowledgePoint> newKnowledgePoints = newIds
                .Select(knowledgePointId => new QuestionKnowledgePoint(question.Id, knowledgePointId))
                .ToList();
            await QuestionKnowledgePointRepository.InsertManyAsync(newKnowledgePoints);
        }
    }

    public virtual async Task SetContentAsync(Question question, string content)
    {
        if (content == question.Content)
        {
            return;
        }
        await CheckContentAsync(content);

        question.Content = content;
    }

    protected virtual async Task CheckContentAsync(string content)
    {
        if (await QuestionRepository.ContentExistsAsync(content))
        {
            throw new QuestionContentAlreadyExistException(content);
        }
    }

    public virtual async Task DeleteAsync(Question question)
    {
        question.Options?.Clear();
        await QuestionKnowledgePointRepository.DeleteByQuestionIdAsync(question.Id);

        await LocalEventBus.PublishAsync(new QuestionDeletedEvent
        {
            QuestionId = question.Id,
            TenantId = question.TenantId
        });

        if (question.Options != null && question.Options.Count > 0)
        {
            await QuestionRepository.UpdateAsync(question);
        }
        await QuestionRepository.DeleteAsync(question);
    }
}