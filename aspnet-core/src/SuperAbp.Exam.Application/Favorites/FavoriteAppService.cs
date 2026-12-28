using Microsoft.AspNetCore.Authorization;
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
    IQuestionRepository questionRepository) : ExamAppService, IFavoriteAppService
{
    public async Task<PagedResultDto<FavoriteListDto>> GetListAsync(GetFavoritesInput input)
    {
        QuestionType? questionType = input.QuestionType.HasValue ? QuestionType.FromValue(input.QuestionType.Value) : null;
        List<FavoriteWithDetails> favorites = await favoriteRepository
            .GetListAsync(input.Sorting ?? FavoriteConsts.DefaultSorting, input.SkipCount,
                input.MaxResultCount, creatorId: CurrentUser.GetId(),
                input.QuestionContent, questionType);
        long totalCount = await favoriteRepository.CountAsync(CurrentUser.GetId(), input.QuestionContent, questionType);
        List<FavoriteListDto> dtos = ObjectMapper.Map<List<FavoriteWithDetails>, List<FavoriteListDto>>(favorites);
        return new PagedResultDto<FavoriteListDto>(totalCount, dtos);
    }

    public async Task<long> GetCountAsync()
    {
        return await favoriteRepository.CountAsync(CurrentUser.GetId());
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