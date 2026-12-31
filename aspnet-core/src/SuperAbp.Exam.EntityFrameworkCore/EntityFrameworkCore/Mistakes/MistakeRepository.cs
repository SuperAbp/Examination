using Microsoft.EntityFrameworkCore;
using SuperAbp.Exam.Favorites;
using SuperAbp.Exam.Mistakes;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.QuestionManagement.QuestionKnowledgePoints;
using SuperAbp.Exam.QuestionManagement.Questions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;

namespace SuperAbp.Exam.EntityFrameworkCore.Mistakes;

public class MistakeRepository(IDbContextProvider<IExamDbContext> dbContextProvider)
    : EfCoreRepository<IExamDbContext, Mistake, Guid>(dbContextProvider), IMistakeRepository
{
    public async Task<List<MistakeWithDetails>> GetListAsync(
        string? sorting = null,
        int skipCount = 0,
        int maxResultCount = Int32.MaxValue,
        Guid? userId = null,
        string? questionContent = null,
        QuestionType? questionType = null,
        Guid? questionBankId = null,
        IReadOnlyCollection<Guid>? knowledgePointIds = null,
        CancellationToken cancellationToken = default)
    {
        var query = (await GetQueryableAsync(userId, questionContent, questionType, questionBankId, knowledgePointIds))
            .OrderBy(string.IsNullOrWhiteSpace(sorting) ? FavoriteConsts.DefaultSorting : sorting)
            .Skip(skipCount)
            .Take(maxResultCount);
        return await query.ToListAsync(cancellationToken: cancellationToken);
    }

    public async Task<long> CountAsync(
        Guid? userId,
        string? questionContent = null,
        QuestionType? questionType = null,
        Guid? questionBankId = null,
        IReadOnlyCollection<Guid>? knowledgePointIds = null,
        CancellationToken cancellationToken = default)
    {
        return await (await GetQueryableAsync(userId, questionContent, questionType, questionBankId, knowledgePointIds))
            .LongCountAsync(cancellationToken);
    }

    private async Task<IQueryable<MistakeWithDetails>> GetQueryableAsync(
        Guid? userId,
        string? questionContent = null,
        QuestionType? questionType = null,
        Guid? questionBankId = null,
        IReadOnlyCollection<Guid>? knowledgePointIds = null)
    {
        var dbContext = await GetDbContextAsync();
        IQueryable<Mistake> queryable = (await GetQueryableAsync())
            .WhereIf(userId.HasValue, p => p.UserId == userId.Value);
        IQueryable<Question> questionQueryable = dbContext.Set<Question>().AsQueryable();
        IQueryable<QuestionBank> bankQueryable = dbContext.Set<QuestionBank>().AsQueryable();

        var joined = (from mistake in queryable
                join question in questionQueryable on mistake.QuestionId equals question.Id
                join bank in bankQueryable on question.QuestionBankId equals bank.Id
                select new MistakeWithDetails()
                {
                    Id = mistake.Id,
                    QuestionId = question.Id,
                    QuestionBankId = question.QuestionBankId,
                    QuestionBankTitle = bank.Title,
                    QuestionContent = question.Content,
                    QuestionType = question.QuestionType,
                    ErrorCount = mistake.ErrorCount,
                    CreationTime = mistake.CreationTime
                })
                .WhereIf(!string.IsNullOrWhiteSpace(questionContent), f => f.QuestionContent.Contains(questionContent!))
                .WhereIf(questionType is not null, f => f.QuestionType == questionType)
                .WhereIf(questionBankId.HasValue, f => f.QuestionBankId == questionBankId!.Value);

        if (knowledgePointIds is not null)
        {
            if (knowledgePointIds.Count == 0)
            {
                return joined.Where(_ => false);
            }

            IQueryable<QuestionKnowledgePoint> qkpQueryable = dbContext.Set<QuestionKnowledgePoint>().AsQueryable();
            joined = joined.Where(m =>
                qkpQueryable.Any(qkp => qkp.QuestionId == m.QuestionId && knowledgePointIds.Contains(qkp.KnowledgePointId)));
        }

        return joined;
    }

    public async Task DeleteByQuestionIdAsync(Guid questionId)
    {
        await DeleteAsync(m => m.QuestionId == questionId);
    }
}