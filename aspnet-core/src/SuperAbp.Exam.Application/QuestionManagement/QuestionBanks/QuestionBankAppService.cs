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

        public virtual async Task<ListResultDto<QuestionBankKnowledgePointNodeDto>> GetKnowledgePointsAsync(Guid id)
        {
            await questionBankRepository.GetAsync(id);

            List<KnowledgePoint> knowledgePoints = await GetOrderedBankKnowledgePointsAsync(id);
            if (knowledgePoints.Count == 0)
            {
                return new ListResultDto<QuestionBankKnowledgePointNodeDto>([]);
            }

            List<Guid> knowledgePointIds = knowledgePoints.Select(kp => kp.Id).ToList();
            var qkpQueryable = await questionKnowledgePointRepository.GetQueryableAsync();
            var questionQueryable = await questionRepository.GetQueryableAsync();
            var pairs = await AsyncExecuter.ToListAsync(
                from qkp in qkpQueryable
                join q in questionQueryable on qkp.QuestionId equals q.Id
                where q.QuestionBankId == id && knowledgePointIds.Contains(qkp.KnowledgePointId)
                select new { qkp.KnowledgePointId, qkp.QuestionId });

            Dictionary<Guid, HashSet<Guid>> directQuestionIdsByKp = pairs
                .GroupBy(x => x.KnowledgePointId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.QuestionId).ToHashSet());

            Guid userId = CurrentUser.GetId();
            var trainingQueryable = await trainingRepository.GetQueryableAsync();
            List<Guid> trainedQuestionIds = await AsyncExecuter.ToListAsync(
                trainingQueryable
                    .Where(t => t.UserId == userId
                                && t.QuestionBankId == id
                                && t.TrainingSource == TrainingSource.QuestionBank)
                    .Select(t => t.QuestionId));

            List<QuestionBankKnowledgePointNodeDto> tree = BuildKnowledgePointTree(
                knowledgePoints,
                directQuestionIdsByKp,
                trainedQuestionIds.ToHashSet());

            return new ListResultDto<QuestionBankKnowledgePointNodeDto>(tree);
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

            List<KnowledgePoint> bankKnowledgePoints = await GetOrderedBankKnowledgePointsAsync(id);
            List<Guid> questionIds = questions.Select(q => q.Id).ToList();
            Dictionary<Guid, List<(Guid Id, string Name)>> knowledgePointsByQuestion = [];
            Dictionary<Guid, HashSet<Guid>> directQuestionIdsByKp = [];
            if (questionIds.Count > 0)
            {
                var qkpQueryable = await questionKnowledgePointRepository.GetQueryableAsync();
                var kpQueryable = await knowledgePointRepository.GetQueryableAsync();
                var kpPairs = await AsyncExecuter.ToListAsync(
                    from qkp in qkpQueryable
                    join kp in kpQueryable on qkp.KnowledgePointId equals kp.Id
                    where questionIds.Contains(qkp.QuestionId)
                    select new { qkp.QuestionId, kp.Id, kp.Name });

                knowledgePointsByQuestion = kpPairs
                    .GroupBy(x => x.QuestionId)
                    .ToDictionary(g => g.Key, g => g.Select(x => (x.Id, x.Name)).ToList());

                directQuestionIdsByKp = kpPairs
                    .GroupBy(x => x.Id)
                    .ToDictionary(g => g.Key, g => g.Select(x => x.QuestionId).ToHashSet());
            }

            List<QuestionDetailDto> questionDtos = questions.Select(q =>
            {
                var dto = ObjectMapper.Map<Question, QuestionDetailDto>(q);
                dto.Options = ObjectMapper.Map<List<QuestionOption>, List<QuestionOptionDto>>(
                    q.Options.OrderBy(o => o.Sort).ToList());
                if (knowledgePointsByQuestion.TryGetValue(q.Id, out var kps))
                {
                    dto.KnowledgePointIds = kps.Select(x => x.Id).ToArray();
                    dto.KnowledgePoints = kps.Select(x => x.Name).ToArray();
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
                trainingQueryable
                    .Where(t => t.UserId == userId && t.QuestionBankId == id)
                    .OrderBy(t => t.LastModificationTime ?? t.CreationTime)
                    .ThenBy(t => t.Id));

            HashSet<Guid> trainedQuestionIds = trainings
                .Where(t => t.TrainingSource == TrainingSource.QuestionBank)
                .Select(t => t.QuestionId)
                .ToHashSet();

            List<QuestionBankKnowledgePointNodeDto> knowledgePointTree = BuildKnowledgePointTree(
                bankKnowledgePoints,
                directQuestionIdsByKp,
                trainedQuestionIds);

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
                KnowledgePoints = knowledgePointTree,
                Questions = questionDtos,
                Trainings = ObjectMapper.Map<List<Training>, List<TrainingListDto>>(trainings),
                FavoriteQuestionIds = favoriteQuestionIds
            };
        }

        private async Task<List<KnowledgePoint>> GetOrderedBankKnowledgePointsAsync(Guid questionBankId)
        {
            var kpQueryable = await knowledgePointRepository.GetQueryableAsync();
            return await AsyncExecuter.ToListAsync(
                kpQueryable
                    .Where(kp => kp.QuestionBankId == questionBankId)
                    .OrderBy(kp => kp.CreationTime)
                    .ThenBy(kp => kp.Id));
        }

        private static List<QuestionBankKnowledgePointNodeDto> BuildKnowledgePointTree(
            List<KnowledgePoint> knowledgePoints,
            Dictionary<Guid, HashSet<Guid>> directQuestionIdsByKp,
            HashSet<Guid> trainedQuestionIds)
        {
            if (knowledgePoints.Count == 0)
            {
                return [];
            }

            Dictionary<Guid, List<KnowledgePoint>> childrenByParent = knowledgePoints
                .GroupBy(kp => kp.ParentId ?? Guid.Empty)
                .ToDictionary(g => g.Key, g => g.ToList());

            (List<QuestionBankKnowledgePointNodeDto> nodes, _) = BuildNodes(
                Guid.Empty,
                childrenByParent,
                directQuestionIdsByKp,
                trainedQuestionIds);

            return nodes;
        }

        private static (List<QuestionBankKnowledgePointNodeDto> Nodes, HashSet<Guid> SubtreeQuestionIds) BuildNodes(
            Guid parentId,
            Dictionary<Guid, List<KnowledgePoint>> childrenByParent,
            Dictionary<Guid, HashSet<Guid>> directQuestionIdsByKp,
            HashSet<Guid> trainedQuestionIds)
        {
            if (!childrenByParent.TryGetValue(parentId, out var children))
            {
                return ([], []);
            }

            List<QuestionBankKnowledgePointNodeDto> nodes = [];
            HashSet<Guid> allSubtreeQuestionIds = [];

            foreach (KnowledgePoint kp in children)
            {
                (List<QuestionBankKnowledgePointNodeDto> childNodes, HashSet<Guid> childQuestionIds) = BuildNodes(
                    kp.Id,
                    childrenByParent,
                    directQuestionIdsByKp,
                    trainedQuestionIds);

                HashSet<Guid> nodeQuestionIds = new(childQuestionIds);
                if (directQuestionIdsByKp.TryGetValue(kp.Id, out var directIds))
                {
                    nodeQuestionIds.UnionWith(directIds);
                }

                nodes.Add(new QuestionBankKnowledgePointNodeDto
                {
                    Id = kp.Id,
                    ParentId = kp.ParentId,
                    Name = kp.Name,
                    QuestionCount = nodeQuestionIds.Count,
                    TrainedCount = nodeQuestionIds.Count(qId => trainedQuestionIds.Contains(qId)),
                    Children = childNodes
                });

                allSubtreeQuestionIds.UnionWith(nodeQuestionIds);
            }

            return (nodes, allSubtreeQuestionIds);
        }
    }
}