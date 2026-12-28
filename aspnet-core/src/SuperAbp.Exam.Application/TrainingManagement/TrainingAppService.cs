using SuperAbp.Exam.QuestionManagement.Questions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using SuperAbp.Exam.Mistakes;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Users;

namespace SuperAbp.Exam.TrainingManagement;

[Authorize]
public class TrainingAppService(
    ITrainingRepository trainingRepository,
    IQuestionBankRepository questionBankRepository,
    IQuestionRepository questionRepository,
    IMistakeRepository mistakeRepository)
    : ExamAppService, ITrainingAppService
{
    public async Task<ListResultDto<TrainingListDto>> GetListAsync(GetTrainsInput input)
    {
        List<Training> trains = await trainingRepository
            .GetListAsync(trainingSource: input.TrainingSource, questionRepositoryId: input.QuestionBankId, userId: CurrentUser.GetId());

        List<TrainingListDto> dtos = ObjectMapper.Map<List<Training>, List<TrainingListDto>>(trains);

        return new ListResultDto<TrainingListDto>(dtos);
    }

    public async Task<TrainingListDto> CreateAsync(TrainingCreateDto input)
    {
        if (!await questionBankRepository.IdExistsAsync(input.QuestionBankId))
        {
            throw new UserFriendlyException("题库不存在");
        }
        if (!await questionRepository.AnyAsync(input.QuestionBankId, input.QuestionId))
        {
            throw new UserFriendlyException("题目不存在");
        }
        if (await trainingRepository.AnyQuestionAsync(TrainingSource.FromValue(input.TrainingSource), input.QuestionId))
        {
            throw new UserFriendlyException("请勿重复答题");
        }
        Training training = new(GuidGenerator.Create(), CurrentUser.GetId(), input.QuestionBankId, input.QuestionId, TrainingSource.FromValue(input.TrainingSource));
        training.SetRight(input.Right);
        await trainingRepository.InsertAsync(training);
        return ObjectMapper.Map<Training, TrainingListDto>(training);
    }

    public async Task SetIsRightAsync(Guid id, bool right)
    {
        var training = await trainingRepository.GetAsync(id);
        training.SetRight(right);
        await trainingRepository.UpdateAsync(training);
    }

    public async Task<TrainingSyncResultDto> SyncAsync(TrainingSyncInput input)
    {
        var result = new TrainingSyncResultDto();
        if (input.Items.Count == 0)
        {
            return result;
        }

        Guid userId = CurrentUser.GetId();

        var mergedItems = input.Items
            .GroupBy(x => (x.QuestionId, x.TrainingSource))
            .Select(g =>
            {
                var latest = g.OrderByDescending(x => x.ClientUpdatedAt).First();
                return new TrainingSyncItemDto
                {
                    QuestionId = latest.QuestionId,
                    QuestionBankId = latest.QuestionBankId,
                    TrainingSource = latest.TrainingSource,
                    Right = latest.Right,
                    ClientUpdatedAt = latest.ClientUpdatedAt,
                    WrongCountDelta = g.Sum(x => Math.Max(0, x.WrongCountDelta))
                };
            })
            .ToList();

        List<Guid> requestedQuestionIds = mergedItems.Select(x => x.QuestionId).Distinct().ToList();
        var questionQueryable = await questionRepository.GetQueryableAsync();
        var existingQuestions = await AsyncExecuter.ToListAsync(
            questionQueryable
                .Where(q => requestedQuestionIds.Contains(q.Id))
                .Select(q => new { q.Id, q.QuestionBankId }));
        var questionBankMap = existingQuestions.ToDictionary(q => q.Id, q => q.QuestionBankId);

        List<Guid> validQuestionIds = questionBankMap.Keys.ToList();

        var trainingQueryable = await trainingRepository.GetQueryableAsync();
        List<Training> existingTrainings = validQuestionIds.Count > 0
            ? await AsyncExecuter.ToListAsync(
                trainingQueryable.Where(t => t.UserId == userId && validQuestionIds.Contains(t.QuestionId)))
            : [];
        var trainingMap = existingTrainings.ToDictionary(t => (t.QuestionId, t.TrainingSource.Value));

        var mistakeQueryable = await mistakeRepository.GetQueryableAsync();
        List<Mistake> existingMistakes = validQuestionIds.Count > 0
            ? await AsyncExecuter.ToListAsync(
                mistakeQueryable.Where(m => m.UserId == userId && validQuestionIds.Contains(m.QuestionId)))
            : [];
        var mistakeMap = existingMistakes.ToDictionary(m => m.QuestionId);

        HashSet<Guid> deletedQuestionIds = [];
        List<Training> resultTrainings = [];

        foreach (var item in mergedItems)
        {
            if (!questionBankMap.TryGetValue(item.QuestionId, out var actualQuestionBankId))
            {
                deletedQuestionIds.Add(item.QuestionId);
                continue;
            }

            var source = TrainingSource.FromValue(item.TrainingSource);
            DateTime effectiveTime = Clock.Normalize(item.ClientUpdatedAt);

            if (trainingMap.TryGetValue((item.QuestionId, item.TrainingSource), out var existing))
            {
                DateTime serverUpdatedAt = existing.LastModificationTime ?? existing.CreationTime;
                if (effectiveTime >= serverUpdatedAt)
                {
                    existing.QuestionBankId = actualQuestionBankId;
                    existing.ApplySyncedState(item.Right, effectiveTime);
                    await trainingRepository.UpdateAsync(existing);
                    result.SyncedCount++;
                }
                else
                {
                    result.SkippedCount++;
                }

                resultTrainings.Add(existing);
            }
            else
            {
                var training = new Training(
                    GuidGenerator.Create(),
                    userId,
                    actualQuestionBankId,
                    item.QuestionId,
                    source)
                {
                    CreationTime = effectiveTime
                };
                training.ApplySyncedState(item.Right, effectiveTime);
                await trainingRepository.InsertAsync(training);
                trainingMap[(item.QuestionId, item.TrainingSource)] = training;
                result.SyncedCount++;
                resultTrainings.Add(training);
            }

            if (item.WrongCountDelta > 0)
            {
                if (mistakeMap.TryGetValue(item.QuestionId, out var existingMistake))
                {
                    existingMistake.ErrorCount += item.WrongCountDelta;
                    await mistakeRepository.UpdateAsync(existingMistake);
                }
                else
                {
                    var newMistake = new Mistake(GuidGenerator.Create(), item.QuestionId, userId)
                    {
                        ErrorCount = item.WrongCountDelta
                    };
                    await mistakeRepository.InsertAsync(newMistake);
                    mistakeMap[item.QuestionId] = newMistake;
                }
            }
        }

        result.DeletedQuestionIds = deletedQuestionIds.ToList();
        result.Trainings = ObjectMapper.Map<List<Training>, List<TrainingListDto>>(resultTrainings);
        return result;
    }
}