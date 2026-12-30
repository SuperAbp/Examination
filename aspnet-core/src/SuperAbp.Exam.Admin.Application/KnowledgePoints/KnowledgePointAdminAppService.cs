using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using SuperAbp.Exam.KnowledgePoints;
using SuperAbp.Exam.Permissions;
using Volo.Abp.Application.Dtos;
using Volo.Abp.ObjectMapping;

namespace SuperAbp.Exam.Admin.KnowledgePoints;

[Authorize(ExamPermissions.KnowledgePoints.Default)]
public class KnowledgePointAdminAppService(IKnowledgePointRepository knowledgePointRepository,
    KnowledgePointManager knowledgePointManager) : ExamAppService, IKnowledgePointAdminAppService
{
    public IKnowledgePointRepository KnowledgePointRepository { get; } = knowledgePointRepository;
    public KnowledgePointManager KnowledgePointManager { get; } = knowledgePointManager;

    public async Task<ListResultDto<KnowledgePointNodeDto>> GetAllAsync(GetKnowledgePointsInput input)
    {
        List<KnowledgePoint> knowledgePoints = await KnowledgePointRepository.GetListAsync(input.QuestionBankId, input.Name);
        List<KnowledgePointNodeDto> dtos = BuildTree(knowledgePoints);
        return new ListResultDto<KnowledgePointNodeDto>(dtos);
    }

    private List<KnowledgePointNodeDto> BuildTree(List<KnowledgePoint> knowledgePoints)
    {
        var groupedByParentId = knowledgePoints
            .GroupBy(kp => kp.ParentId ?? Guid.Empty)
            .ToDictionary(g => g.Key, g => g.ToList());

        return BuildTreeNodes(Guid.Empty, groupedByParentId);
    }

    private List<KnowledgePointNodeDto> BuildTreeNodes(Guid parentId, Dictionary<Guid, List<KnowledgePoint>> groupedByParentId)
    {
        if (!groupedByParentId.TryGetValue(parentId, out var children))
        {
            return new List<KnowledgePointNodeDto>();
        }

        return children.Select(kp => new KnowledgePointNodeDto
        {
            Id = kp.Id,
            QuestionBankId = kp.QuestionBankId,
            Name = kp.Name,
            Children = BuildTreeNodes(kp.Id, groupedByParentId) // Recursively build child nodes
        }).ToList();
    }

    public async Task<GetKnowledgePointForEditorOutput> GetEditorAsync(Guid id)
    {
        KnowledgePoint knowledgePoint = await KnowledgePointRepository.GetAsync(id);
        return ObjectMapper.Map<KnowledgePoint, GetKnowledgePointForEditorOutput>(knowledgePoint);
    }

    [Authorize(ExamPermissions.KnowledgePoints.Create)]
    public async Task<Guid> CreateAsync(KnowledgePointCreateDto input)
    {
        KnowledgePoint knowledgePoint = await KnowledgePointManager.CreateAsync(input.QuestionBankId, input.Name, input.ParentId);
        await KnowledgePointRepository.InsertAsync(knowledgePoint);
        return knowledgePoint.Id;
    }

    [Authorize(ExamPermissions.KnowledgePoints.Update)]
    public async Task UpdateAsync(Guid id, KnowledgePointUpdateDto input)
    {
        KnowledgePoint knowledgePoint = await KnowledgePointRepository.GetAsync(id);
        await KnowledgePointManager.UpdateAsync(knowledgePoint, input.Name, input.ParentId);
        await KnowledgePointRepository.UpdateAsync(knowledgePoint);
    }

    [Authorize(ExamPermissions.KnowledgePoints.Delete)]
    public async Task DeleteAsync(Guid id)
    {
        KnowledgePoint knowledgePoint = await KnowledgePointRepository.GetAsync(id);
        await KnowledgePointManager.DeleteAsync(knowledgePoint);
    }
}