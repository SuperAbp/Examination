using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using SuperAbp.Exam.Favorites;
using SuperAbp.Exam.KnowledgePoints;
using SuperAbp.Exam.QuestionManagement.QuestionKnowledgePoints;
using SuperAbp.Exam.QuestionManagement.Questions;
using SuperAbp.Exam.QuestionManagement.Questions.QuestionOptions;
using SuperAbp.Exam.TrainingManagement;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Users;

namespace SuperAbp.Exam.QuestionManagement.QuestionBanks
{
    [Authorize]
    public class QuestionBankAppService(
        IQuestionBankRepository questionBankRepository,
        IQuestionRepository questionRepository,
        IQuestionKnowledgePointRepository questionKnowledgePointRepository,
        IKnowledgePointRepository knowledgePointRepository,
        ITrainingRepository trainingRepository,
        IFavoriteRepository favoriteRepository)
        : ExamAppService, IQuestionBankAppService
    {
        public virtual async Task<ListResultDto<int>> GetQuestionTypesAsync(Guid id)
        {
            List<QuestionType> questionTypes = await questionRepository.GetQuestionTypesAsync(id);
            return new ListResultDto<int>(questionTypes.Select(q => q.Value).ToArray());
        }

        public virtual async Task<PagedResultDto<QuestionBankListDto>> GetListAsync(GetQuestionBanksInput input)
        {
            long totalCount = await questionBankRepository.GetCountAsync(input.Title);

            List<QuestionBank> entities = await questionBankRepository
                .GetListAsync(input.Sorting ?? QuestionBankConsts.DefaultSorting, input.SkipCount,
                    input.MaxResultCount, input.Title);

            List<QuestionBankListDto> dtos = ObjectMapper.Map<List<QuestionBank>, List<QuestionBankListDto>>(entities);
            return new PagedResultDto<QuestionBankListDto>(totalCount, dtos);
        }

        public async Task<QuestionBankDetailDto> GetAsync(Guid id)
        {
            QuestionBank questionRepo = await questionBankRepository.GetAsync(id);

            QuestionBankDetailDto dto = ObjectMapper.Map<QuestionBank, QuestionBankDetailDto>(questionRepo);
            return dto;
        }

        public virtual async Task<QuestionBankOfflinePackageDto> GetOfflinePackageAsync(Guid id, long? version = null)
        {
            QuestionBank bank = await questionBankRepository.GetAsync(id);
            if (version.HasValue && version.Value == bank.ContentVersion)
            {
                return new QuestionBankOfflinePackageDto
                {
                    QuestionBankId = bank.Id,
                    ContentVersion = bank.ContentVersion,
                    NotModified = true
                };
            }

            var questionQueryable = await questionRepository.WithDetailsAsync(q => q.Options);
            List<Question> questions = await AsyncExecuter.ToListAsync(
                questionQueryable
                    .Where(q => q.QuestionBankId == id)
                    .OrderBy(q => q.CreationTime)
                    .ThenBy(q => q.Id));

            List<Guid> questionIds = questions.Select(q => q.Id).ToList();
            Dictionary<Guid, string[]> knowledgePointMap = [];
            if (questionIds.Count > 0)
            {
                var qkpQueryable = await questionKnowledgePointRepository.GetQueryableAsync();
                var kpQueryable = await knowledgePointRepository.GetQueryableAsync();
                var kpPairs = await AsyncExecuter.ToListAsync(
                    from qkp in qkpQueryable
                    join kp in kpQueryable on qkp.KnowledgePointId equals kp.Id
                    where questionIds.Contains(qkp.QuestionId)
                    select new { qkp.QuestionId, kp.Name });

                knowledgePointMap = kpPairs
                    .GroupBy(x => x.QuestionId)
                    .ToDictionary(g => g.Key, g => g.Select(x => x.Name).ToArray());
            }

            List<QuestionDetailDto> questionDtos = questions.Select(q =>
            {
                var dto = ObjectMapper.Map<Question, QuestionDetailDto>(q);
                dto.Options = ObjectMapper.Map<List<QuestionOption>, List<QuestionOptionDto>>(
                    q.Options.OrderBy(o => o.Sort).ToList());
                if (knowledgePointMap.TryGetValue(q.Id, out var kpNames))
                {
                    dto.KnowledgePoints = kpNames;
                }
                return dto;
            }).ToList();

            int[] questionTypes = questions
                .Select(q => q.QuestionType.Value)
                .Distinct()
                .OrderBy(v => v)
                .ToArray();

            Guid userId = CurrentUser.GetId();
            var trainingQueryable = await trainingRepository.GetQueryableAsync();
            List<Training> trainings = await AsyncExecuter.ToListAsync(
                trainingQueryable.Where(t => t.UserId == userId && t.QuestionBankId == id));

            List<Guid> favoriteQuestionIds = [];
            if (questionIds.Count > 0)
            {
                var favoriteQueryable = await favoriteRepository.GetQueryableAsync();
                favoriteQuestionIds = await AsyncExecuter.ToListAsync(
                    favoriteQueryable
                        .Where(f => f.CreatorId == userId && questionIds.Contains(f.QuestionId))
                        .Select(f => f.QuestionId));
            }

            return new QuestionBankOfflinePackageDto
            {
                QuestionBankId = bank.Id,
                ContentVersion = bank.ContentVersion,
                NotModified = false,
                QuestionBank = ObjectMapper.Map<QuestionBank, QuestionBankDetailDto>(bank),
                QuestionTypes = questionTypes,
                Questions = questionDtos,
                Trainings = ObjectMapper.Map<List<Training>, List<TrainingListDto>>(trainings),
                FavoriteQuestionIds = favoriteQuestionIds
            };
        }
    }
}