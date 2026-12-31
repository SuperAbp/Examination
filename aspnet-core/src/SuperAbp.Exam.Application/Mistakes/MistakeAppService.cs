using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using SuperAbp.Exam.KnowledgePoints;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.QuestionManagement.QuestionKnowledgePoints;
using SuperAbp.Exam.QuestionManagement.Questions;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Users;

namespace SuperAbp.Exam.Mistakes;

[Authorize]
public class MistakeAppService(
    IMistakeRepository mistakeRepository,
    IQuestionRepository questionRepository,
    IQuestionBankRepository questionBankRepository,
    IKnowledgePointRepository knowledgePointRepository,
    IQuestionKnowledgePointRepository questionKnowledgePointRepository)
    : ExamAppService, IMistakeAppService
{
    public async Task<PagedResultDto<MistakeListDto>> GetListAsync(GetMistakesInput input)
    {
        QuestionType? questionType = input.QuestionType.HasValue ? QuestionType.FromValue(input.QuestionType.Value) : null;
        List<Guid>? subtreeIds = null;
        if (input.KnowledgePointId.HasValue)
        {
            List<KnowledgePoint> kps = await knowledgePointRepository.GetListAsync(questionBankId: input.QuestionBankId);
            subtreeIds = KnowledgePointTreeHelper.CollectSubtreeIds(kps, input.KnowledgePointId.Value);
            if (subtreeIds.Count == 0)
            {
                return new PagedResultDto<MistakeListDto>(0, []);
            }
        }

        Guid userId = CurrentUser.GetId();
        List<MistakeWithDetails> mistakes = await mistakeRepository.GetListAsync(
            sorting: input.Sorting,
            skipCount: input.SkipCount,
            maxResultCount: input.MaxResultCount,
            userId: userId,
            questionContent: input.QuestionContent,
            questionType: questionType,
            questionBankId: input.QuestionBankId,
            knowledgePointIds: subtreeIds
        );
        long totalCount = await mistakeRepository.CountAsync(
            userId: userId,
            questionContent: input.QuestionContent,
            questionType: questionType,
            questionBankId: input.QuestionBankId,
            knowledgePointIds: subtreeIds
        );
        List<MistakeListDto> dtos = ObjectMapper.Map<List<MistakeWithDetails>, List<MistakeListDto>>(mistakes);

        if (dtos.Count > 0)
        {
            await PopulateKnowledgePointsAsync(dtos);
        }

        return new PagedResultDto<MistakeListDto>(totalCount, dtos);
    }

    public async Task<long> GetCountAsync(Guid? questionBankId = null)
    {
        return await mistakeRepository.CountAsync(CurrentUser.GetId(), questionBankId: questionBankId);
    }

    public async Task<ListResultDto<PracticeQuestionBankSummaryDto>> GetQuestionBanksAsync()
    {
        Guid userId = CurrentUser.GetId();
        var mistakeQueryable = await mistakeRepository.GetQueryableAsync();
        var questionQueryable = await questionRepository.GetQueryableAsync();
        var bankQueryable = await questionBankRepository.GetQueryableAsync();

        var grouped = await AsyncExecuter.ToListAsync(
            from m in mistakeQueryable
            join q in questionQueryable on m.QuestionId equals q.Id
            join b in bankQueryable on q.QuestionBankId equals b.Id
            where m.UserId == userId
            group q.Id by new { b.Id, b.Title, b.CreationTime } into g
            orderby g.Key.CreationTime, g.Key.Id
            select new PracticeQuestionBankSummaryDto
            {
                Id = g.Key.Id,
                Title = g.Key.Title,
                QuestionCount = g.Count()
            });

        return new ListResultDto<PracticeQuestionBankSummaryDto>(grouped);
    }

    public async Task<ListResultDto<QuestionBankKnowledgePointNodeDto>> GetKnowledgePointsAsync(Guid questionBankId)
    {
        var kpQueryable = await knowledgePointRepository.GetQueryableAsync();
        List<KnowledgePoint> knowledgePoints = await AsyncExecuter.ToListAsync(
            kpQueryable
                .Where(kp => kp.QuestionBankId == questionBankId)
                .OrderBy(kp => kp.CreationTime)
                .ThenBy(kp => kp.Id));

        if (knowledgePoints.Count == 0)
        {
            return new ListResultDto<QuestionBankKnowledgePointNodeDto>([]);
        }

        Guid userId = CurrentUser.GetId();
        List<Guid> knowledgePointIds = knowledgePoints.Select(kp => kp.Id).ToList();
        var mistakeQueryable = await mistakeRepository.GetQueryableAsync();
        var questionQueryable = await questionRepository.GetQueryableAsync();
        var qkpQueryable = await questionKnowledgePointRepository.GetQueryableAsync();

        var pairs = await AsyncExecuter.ToListAsync(
            from m in mistakeQueryable
            join q in questionQueryable on m.QuestionId equals q.Id
            join qkp in qkpQueryable on q.Id equals qkp.QuestionId
            where m.UserId == userId
                  && q.QuestionBankId == questionBankId
                  && knowledgePointIds.Contains(qkp.KnowledgePointId)
            select new { qkp.KnowledgePointId, qkp.QuestionId });

        Dictionary<Guid, HashSet<Guid>> directQuestionIdsByKp = pairs
            .GroupBy(x => x.KnowledgePointId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.QuestionId).ToHashSet());

        List<QuestionBankKnowledgePointNodeDto> tree =
            KnowledgePointTreeHelper.BuildPrunedTree(knowledgePoints, directQuestionIdsByKp);

        return new ListResultDto<QuestionBankKnowledgePointNodeDto>(tree);
    }

    private async Task PopulateKnowledgePointsAsync(List<MistakeListDto> dtos)
    {
        List<Guid> questionIds = dtos.Select(d => d.QuestionId).Distinct().ToList();
        var qkpQueryable = await questionKnowledgePointRepository.GetQueryableAsync();
        var kpQueryable = await knowledgePointRepository.GetQueryableAsync();
        var kpPairs = await AsyncExecuter.ToListAsync(
            from qkp in qkpQueryable
            join kp in kpQueryable on qkp.KnowledgePointId equals kp.Id
            where questionIds.Contains(qkp.QuestionId)
            orderby kp.CreationTime, kp.Id
            select new { qkp.QuestionId, kp.Id, kp.Name });

        var kpMap = kpPairs
            .GroupBy(x => x.QuestionId)
            .ToDictionary(g => g.Key, g => g.Select(x => (x.Id, x.Name)).ToList());

        foreach (MistakeListDto dto in dtos)
        {
            if (kpMap.TryGetValue(dto.QuestionId, out var kps))
            {
                dto.KnowledgePointIds = kps.Select(x => x.Id).ToArray();
                dto.KnowledgePoints = kps.Select(x => x.Name).ToArray();
            }
        }
    }
}