using Microsoft.AspNetCore.Authorization;
using SuperAbp.Exam.KnowledgePoints;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.QuestionManagement.QuestionKnowledgePoints;
using SuperAbp.Exam.QuestionManagement.Questions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Users;

namespace SuperAbp.Exam.Favorites;

[Authorize]
public class FavoriteAppService(
    IFavoriteRepository favoriteRepository,
    IQuestionRepository questionRepository,
    IQuestionBankRepository questionBankRepository,
    IKnowledgePointRepository knowledgePointRepository,
    IQuestionKnowledgePointRepository questionKnowledgePointRepository) : ExamAppService, IFavoriteAppService
{
    public async Task<PagedResultDto<FavoriteListDto>> GetListAsync(GetFavoritesInput input)
    {
        QuestionType? questionType = input.QuestionType.HasValue ? QuestionType.FromValue(input.QuestionType.Value) : null;
        List<Guid>? subtreeIds = null;
        if (input.KnowledgePointId.HasValue)
        {
            List<KnowledgePoint> kps = await knowledgePointRepository.GetListAsync(questionBankId: input.QuestionBankId);
            subtreeIds = KnowledgePointTreeHelper.CollectSubtreeIds(kps, input.KnowledgePointId.Value);
            if (subtreeIds.Count == 0)
            {
                return new PagedResultDto<FavoriteListDto>(0, []);
            }
        }

        Guid userId = CurrentUser.GetId();
        List<FavoriteWithDetails> favorites = await favoriteRepository
            .GetListAsync(input.Sorting ?? FavoriteConsts.DefaultSorting, input.SkipCount,
                input.MaxResultCount, creatorId: userId,
                input.QuestionContent, questionType,
                input.QuestionBankId, subtreeIds);
        long totalCount = await favoriteRepository.CountAsync(
            userId, input.QuestionContent, questionType, input.QuestionBankId, subtreeIds);
        List<FavoriteListDto> dtos = ObjectMapper.Map<List<FavoriteWithDetails>, List<FavoriteListDto>>(favorites);

        if (dtos.Count > 0)
        {
            await PopulateKnowledgePointsAsync(dtos);
        }

        return new PagedResultDto<FavoriteListDto>(totalCount, dtos);
    }

    public async Task<long> GetCountAsync(Guid? questionBankId = null)
    {
        return await favoriteRepository.CountAsync(CurrentUser.GetId(), questionBankId: questionBankId);
    }

    public async Task<ListResultDto<PracticeQuestionBankSummaryDto>> GetQuestionBanksAsync()
    {
        Guid userId = CurrentUser.GetId();
        var favoriteQueryable = await favoriteRepository.GetQueryableAsync();
        var questionQueryable = await questionRepository.GetQueryableAsync();
        var bankQueryable = await questionBankRepository.GetQueryableAsync();

        var grouped = await AsyncExecuter.ToListAsync(
            from f in favoriteQueryable
            join q in questionQueryable on f.QuestionId equals q.Id
            join b in bankQueryable on q.QuestionBankId equals b.Id
            where f.CreatorId == userId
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
        var favoriteQueryable = await favoriteRepository.GetQueryableAsync();
        var questionQueryable = await questionRepository.GetQueryableAsync();
        var qkpQueryable = await questionKnowledgePointRepository.GetQueryableAsync();

        var pairs = await AsyncExecuter.ToListAsync(
            from f in favoriteQueryable
            join q in questionQueryable on f.QuestionId equals q.Id
            join qkp in qkpQueryable on q.Id equals qkp.QuestionId
            where f.CreatorId == userId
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

    private async Task PopulateKnowledgePointsAsync(List<FavoriteListDto> dtos)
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

        foreach (FavoriteListDto dto in dtos)
        {
            if (kpMap.TryGetValue(dto.QuestionId, out var kps))
            {
                dto.KnowledgePointIds = kps.Select(x => x.Id).ToArray();
                dto.KnowledgePoints = kps.Select(x => x.Name).ToArray();
            }
        }
    }

    public async Task<bool> GetByQuestionIdAsync(Guid questionId)
    {
        return await favoriteRepository.ExistsAsync(CurrentUser.GetId(), questionId);
    }

    public async Task CreateAsync(Guid questionId)
    {
        if (await favoriteRepository.ExistsAsync(CurrentUser.GetId(), questionId))
        {
            return;
        }

        Favorite favorite = new(GuidGenerator.Create(), questionId, CurrentUser.GetId(), Clock.Now);
        await favoriteRepository.InsertAsync(favorite);
    }

    public async Task DeleteAsync(Guid questionId)
    {
        await favoriteRepository.DeleteByQuestionIdAsync(questionId);
    }

    public async Task<FavoriteSyncResultDto> SyncAsync(FavoriteSyncInput input)
    {
        var result = new FavoriteSyncResultDto();
        if (input.Items.Count == 0)
        {
            return result;
        }

        Guid userId = CurrentUser.GetId();
        var orderedItems = input.Items
            .OrderBy(x => x.ClientUpdatedAt)
            .ToList();

        List<Guid> requestedQuestionIds = orderedItems.Select(x => x.QuestionId).Distinct().ToList();
        var questionQueryable = await questionRepository.GetQueryableAsync();
        List<Guid> existingQuestionIds = await AsyncExecuter.ToListAsync(
            questionQueryable
                .Where(q => requestedQuestionIds.Contains(q.Id))
                .Select(q => q.Id));
        HashSet<Guid> existingQuestionSet = existingQuestionIds.ToHashSet();

        var favoriteQueryable = await favoriteRepository.GetQueryableAsync();
        List<Favorite> existingFavorites = existingQuestionIds.Count > 0
            ? await AsyncExecuter.ToListAsync(
                favoriteQueryable.Where(f => f.CreatorId == userId && existingQuestionIds.Contains(f.QuestionId)))
            : [];
        var favoriteMap = existingFavorites
            .GroupBy(f => f.QuestionId)
            .ToDictionary(g => g.Key, g => g.First());

        HashSet<Guid> deletedQuestionIds = [];

        foreach (var item in orderedItems)
        {
            if (!existingQuestionSet.Contains(item.QuestionId))
            {
                deletedQuestionIds.Add(item.QuestionId);
                continue;
            }

            if (item.IsFavorite)
            {
                if (!favoriteMap.ContainsKey(item.QuestionId))
                {
                    var favorite = new Favorite(
                        GuidGenerator.Create(),
                        item.QuestionId,
                        userId,
                        Clock.Normalize(item.ClientUpdatedAt));
                    await favoriteRepository.InsertAsync(favorite);
                    favoriteMap[item.QuestionId] = favorite;
                }
                result.SyncedCount++;
            }
            else
            {
                if (favoriteMap.TryGetValue(item.QuestionId, out var existing))
                {
                    await favoriteRepository.DeleteAsync(existing);
                    favoriteMap.Remove(item.QuestionId);
                }
                result.SyncedCount++;
            }
        }

        result.DeletedQuestionIds = deletedQuestionIds.ToList();
        return result;
    }
}