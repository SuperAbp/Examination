using Microsoft.AspNetCore.Authorization;
using SuperAbp.Exam.Favorites;
using SuperAbp.Exam.KnowledgePoints;
using SuperAbp.Exam.Mistakes;
using SuperAbp.Exam.QuestionManagement.QuestionKnowledgePoints;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Users;
using SuperAbp.Exam.QuestionManagement.Questions.QuestionOptions;

namespace SuperAbp.Exam.QuestionManagement.Questions
{
    [Authorize]
    public class QuestionAppService(
        IQuestionRepository questionRepository,
        IFavoriteRepository favoriteRepository,
        IMistakeRepository mistakeRepository,
        IKnowledgePointRepository knowledgePointRepository,
        IQuestionKnowledgePointRepository questionKnowledgePointRepository,
        QuestionManager questionManager) : ExamAppService, IQuestionAppService
    {
        public IQuestionRepository QuestionRepository { get; } = questionRepository;
        public IFavoriteRepository FavoriteRepository { get; } = favoriteRepository;
        protected IMistakeRepository MistakeRepository { get; } = mistakeRepository;
        protected IKnowledgePointRepository KnowledgePointRepository { get; } = knowledgePointRepository;
        protected IQuestionKnowledgePointRepository QuestionKnowledgePointRepository { get; } = questionKnowledgePointRepository;
        protected QuestionManager QuestionManager { get; } = questionManager;

        public virtual async Task<PagedResultDto<QuestionListDto>> GetListAsync(GetQuestionsInput input)
        {
            IQueryable<Question> queryable = await FilterAsync(input);

            long totalCount = await AsyncExecuter.CountAsync(queryable);

            List<Question> entities = await AsyncExecuter.ToListAsync(queryable
                .OrderBy(QuestionConsts.DefaultSorting));

            List<QuestionListDto> dtos = ObjectMapper.Map<List<Question>, List<QuestionListDto>>(entities);

            return new PagedResultDto<QuestionListDto>(totalCount, dtos);
        }

        public async Task<ListResultDto<Guid>> GetIdsAsync(GetQuestionsInput input)
        {
            IQueryable<Question> queryable = await FilterAsync(input);
            List<Guid> ids = await AsyncExecuter.ToListAsync(queryable.Select(q => q.Id));
            return new ListResultDto<Guid>(ids);
        }

        private async Task<IQueryable<Question>> FilterAsync(GetQuestionsInput input)
        {
            IQueryable<Question> queryable = await QuestionRepository.GetQueryableAsync();
            queryable = queryable
                .WhereIf(input.QuestionId.HasValue, q => q.Id == input.QuestionId!.Value)
                .WhereIf(input.QuestionBankId.HasValue, q => q.QuestionBankId == input.QuestionBankId!.Value)
                .WhereIf(!input.Content.IsNullOrWhiteSpace(), q => q.Content.Contains(input.Content!))
                .WhereIf(input.QuestionType.HasValue, q => q.QuestionType == input.QuestionType!.Value);
            if (input.KnowledgePointId.HasValue)
            {
                List<Guid> subtreeIds = await GetKnowledgePointSubtreeIdsAsync(input.QuestionBankId, input.KnowledgePointId.Value);
                if (subtreeIds.Count == 0)
                {
                    return queryable.Where(_ => false);
                }

                var qkpQueryable = await QuestionKnowledgePointRepository.GetQueryableAsync();
                queryable = queryable.Where(q =>
                    qkpQueryable.Any(qkp => qkp.QuestionId == q.Id && subtreeIds.Contains(qkp.KnowledgePointId)));
            }
            if (input.IsFavorite)
            {
                var favoriteQueryable = await FavoriteRepository.GetQueryableAsync();
                queryable = from q in queryable
                            join f in favoriteQueryable on q.Id equals f.QuestionId
                            where f.CreatorId == CurrentUser.GetId()
                            select q;
            }
            if (input.IsMistake)
            {
                var mistakeQueryable = await MistakeRepository.GetQueryableAsync();
                queryable = from q in queryable
                            join m in mistakeQueryable on q.Id equals m.QuestionId
                            where m.UserId == CurrentUser.GetId()
                            select q;
            }
            return queryable;
        }

        private async Task<List<Guid>> GetKnowledgePointSubtreeIdsAsync(Guid? questionBankId, Guid rootKnowledgePointId)
        {
            List<KnowledgePoint> knowledgePoints = await KnowledgePointRepository.GetListAsync(questionBankId: questionBankId);
            if (knowledgePoints.All(kp => kp.Id != rootKnowledgePointId))
            {
                return [];
            }

            Dictionary<Guid, List<Guid>> childrenByParent = knowledgePoints
                .Where(kp => kp.ParentId.HasValue)
                .GroupBy(kp => kp.ParentId!.Value)
                .ToDictionary(g => g.Key, g => g.Select(kp => kp.Id).ToList());

            HashSet<Guid> result = [];
            Queue<Guid> queue = new();
            queue.Enqueue(rootKnowledgePointId);
            while (queue.Count > 0)
            {
                Guid current = queue.Dequeue();
                if (!result.Add(current))
                {
                    continue;
                }

                if (childrenByParent.TryGetValue(current, out var children))
                {
                    foreach (Guid childId in children)
                    {
                        queue.Enqueue(childId);
                    }
                }
            }

            return result.ToList();
        }

        public virtual async Task<QuestionDetailDto> GetAsync(Guid id)
        {
            Question entity = await QuestionRepository.GetAsync(id);
            List<KnowledgePoint> knowledgePoints = await QuestionManager.GetKnowledgePointsAsync(id);
            var dto = ObjectMapper.Map<Question, QuestionDetailDto>(entity);
            dto.Options = ObjectMapper.Map<List<QuestionOption>, List<QuestionOptionDto>>(entity.Options);
            if (knowledgePoints.Count > 0)
            {
                dto.KnowledgePointIds = knowledgePoints.Select(kp => kp.Id).ToArray();
                dto.KnowledgePoints = knowledgePoints.Select(kp => kp.Name).ToArray();
            }

            return dto;
        }
    }
}