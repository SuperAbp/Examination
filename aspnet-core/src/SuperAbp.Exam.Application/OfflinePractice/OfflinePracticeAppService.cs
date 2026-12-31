using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using SuperAbp.Exam.Favorites;
using SuperAbp.Exam.KnowledgePoints;
using SuperAbp.Exam.Mistakes;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.QuestionManagement.QuestionKnowledgePoints;
using SuperAbp.Exam.QuestionManagement.Questions;
using SuperAbp.Exam.QuestionManagement.Questions.QuestionOptions;
using SuperAbp.Exam.TrainingManagement;
using Volo.Abp.Users;

namespace SuperAbp.Exam.OfflinePractice;

[Authorize]
public class OfflinePracticeAppService(
    IFavoriteRepository favoriteRepository,
    IMistakeRepository mistakeRepository,
    IQuestionRepository questionRepository,
    IQuestionBankRepository questionBankRepository,
    IQuestionKnowledgePointRepository questionKnowledgePointRepository,
    IKnowledgePointRepository knowledgePointRepository,
    ITrainingRepository trainingRepository)
    : ExamAppService, IOfflinePracticeAppService
{
    public virtual async Task<UserOfflinePracticePackageDto> GetUserPracticePackageAsync()
    {
        Guid userId = CurrentUser.GetId();

        List<FavoriteWithDetails> favorites = await favoriteRepository.GetListAsync(
            sorting: FavoriteConsts.DefaultSorting,
            skipCount: 0,
            maxResultCount: int.MaxValue,
            creatorId: userId);

        List<MistakeWithDetails> mistakes = await mistakeRepository.GetListAsync(
            sorting: null,
            skipCount: 0,
            maxResultCount: int.MaxValue,
            userId: userId);

        List<FavoriteListDto> favoriteDtos = ObjectMapper.Map<List<FavoriteWithDetails>, List<FavoriteListDto>>(favorites);
        List<MistakeListDto> mistakeDtos = ObjectMapper.Map<List<MistakeWithDetails>, List<MistakeListDto>>(mistakes);

        List<Guid> questionIds = favorites.Select(f => f.QuestionId)
            .Concat(mistakes.Select(m => m.QuestionId))
            .Distinct()
            .ToList();

        List<QuestionDetailDto> questionDtos = [];
        List<Training> trainings = [];
        List<OfflineQuestionBankSummaryDto> bankDtos = [];
        List<OfflineKnowledgePointDto> kpDtos = [];

        if (questionIds.Count > 0)
        {
            var questionQueryable = await questionRepository.WithDetailsAsync(q => q.Options);
            List<Question> questions = await AsyncExecuter.ToListAsync(
                questionQueryable.Where(q => questionIds.Contains(q.Id)));

            var qkpQueryable = await questionKnowledgePointRepository.GetQueryableAsync();
            var kpQueryable = await knowledgePointRepository.GetQueryableAsync();
            var kpPairs = await AsyncExecuter.ToListAsync(
                from qkp in qkpQueryable
                join kp in kpQueryable on qkp.KnowledgePointId equals kp.Id
                where questionIds.Contains(qkp.QuestionId)
                orderby kp.CreationTime, kp.Id
                select new { qkp.QuestionId, kp.Id, kp.Name });

            var knowledgePointMap = kpPairs
                .GroupBy(x => x.QuestionId)
                .ToDictionary(g => g.Key, g => g.Select(x => (x.Id, x.Name)).ToList());

            questionDtos = questions.Select(q =>
            {
                var dto = ObjectMapper.Map<Question, QuestionDetailDto>(q);
                dto.Options = ObjectMapper.Map<List<QuestionOption>, List<QuestionOptionDto>>(
                    q.Options.OrderBy(o => o.Sort).ToList());
                if (knowledgePointMap.TryGetValue(q.Id, out var kps))
                {
                    dto.KnowledgePointIds = kps.Select(x => x.Id).ToArray();
                    dto.KnowledgePoints = kps.Select(x => x.Name).ToArray();
                }
                return dto;
            }).ToList();

            foreach (FavoriteListDto fav in favoriteDtos)
            {
                if (knowledgePointMap.TryGetValue(fav.QuestionId, out var kps))
                {
                    fav.KnowledgePointIds = kps.Select(x => x.Id).ToArray();
                    fav.KnowledgePoints = kps.Select(x => x.Name).ToArray();
                }
            }

            foreach (MistakeListDto mistake in mistakeDtos)
            {
                if (knowledgePointMap.TryGetValue(mistake.QuestionId, out var kps))
                {
                    mistake.KnowledgePointIds = kps.Select(x => x.Id).ToArray();
                    mistake.KnowledgePoints = kps.Select(x => x.Name).ToArray();
                }
            }

            List<Guid> bankIds = questions.Select(q => q.QuestionBankId).Distinct().ToList();
            if (bankIds.Count > 0)
            {
                var bankQueryable = await questionBankRepository.GetQueryableAsync();
                List<QuestionBank> banks = await AsyncExecuter.ToListAsync(
                    bankQueryable
                        .Where(b => bankIds.Contains(b.Id))
                        .OrderBy(b => b.CreationTime)
                        .ThenBy(b => b.Id));

                bankDtos = banks.Select(b => new OfflineQuestionBankSummaryDto
                {
                    Id = b.Id,
                    Title = b.Title,
                    Remark = b.Remark,
                    ContentVersion = b.ContentVersion
                }).ToList();

                List<KnowledgePoint> bankKps = await AsyncExecuter.ToListAsync(
                    kpQueryable
                        .Where(kp => bankIds.Contains(kp.QuestionBankId))
                        .OrderBy(kp => kp.QuestionBankId)
                        .ThenBy(kp => kp.CreationTime)
                        .ThenBy(kp => kp.Id));

                foreach (var group in bankKps.GroupBy(kp => kp.QuestionBankId))
                {
                    int order = 0;
                    foreach (KnowledgePoint kp in group)
                    {
                        kpDtos.Add(new OfflineKnowledgePointDto
                        {
                            Id = kp.Id,
                            QuestionBankId = kp.QuestionBankId,
                            ParentId = kp.ParentId,
                            Name = kp.Name,
                            Order = order++
                        });
                    }
                }
            }

            var trainingQueryable = await trainingRepository.GetQueryableAsync();
            trainings = await AsyncExecuter.ToListAsync(
                trainingQueryable.Where(t => t.UserId == userId && questionIds.Contains(t.QuestionId)));
        }

        return new UserOfflinePracticePackageDto
        {
            Favorites = favoriteDtos,
            Mistakes = mistakeDtos,
            Questions = questionDtos,
            Trainings = ObjectMapper.Map<List<Training>, List<TrainingListDto>>(trainings),
            QuestionBanks = bankDtos,
            KnowledgePoints = kpDtos
        };
    }
}
