using SuperAbp.Exam.ExamManagement.Exams;
using SuperAbp.Exam.KnowledgePoints;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace SuperAbp.Exam.PaperManagement.Papers;

public class PaperManager(IPaperRepository paperRepository,
    IExamRepository examRepository,
    IKnowledgePointRepository knowledgePointRepository) : DomainService
{
    protected IPaperRepository PaperRepository => paperRepository;
    protected IExamRepository ExamRepository => examRepository;
    protected IKnowledgePointRepository KnowledgePointRepository => knowledgePointRepository;

    public virtual async Task<Paper> CreateAsync(PaperType paperType, string name, bool manualReview)
    {
        await CheckNameAsync(name);
        return new Paper(GuidGenerator.Create(), paperType, name, manualReview);
    }

    public virtual async Task SetNameAsync(Paper question, string name)
    {
        if (name == question.Name)
        {
            return;
        }
        await CheckNameAsync(name);

        question.Name = name;
    }

    protected virtual async Task CheckNameAsync(string name)
    {
        if (await PaperRepository.NameExistsAsync(name))
        {
            throw new PaperNameAlreadyExistException(name);
        }
    }

    public virtual async Task DeleteAsync(Paper paper)
    {
        if (await examRepository.ExistsByPaperIdAsync(paper.Id))
        {
            throw new PaperUsedByExamException();
        }
        paper.PaperSections.Clear();
        await PaperRepository.DeleteAsync(paper);
    }

    /// <summary>
    /// 移除题目在所有试卷中的引用
    /// </summary>
    public virtual async Task RemoveQuestionFromAllPapersAsync(Guid questionId, Guid? tenantId = null)
    {
        var papers = await PaperRepository.GetPapersByQuestionIdAsync(questionId);

        if (papers.Count == 0)
        {
            return;
        }

        foreach (var paper in papers)
        {
            paper.RemoveQuestionByQuestionId(questionId);
        }

        await PaperRepository.UpdateManyAsync(papers);
    }

    /// <summary>
    /// 移除知识点在所有试卷规则中的引用
    /// </summary>
    public virtual async Task RemoveKnowledgePointFromAllPapersAsync(Guid knowledgePointId, Guid? tenantId = null)
    {
        var papers = await PaperRepository.GetPapersByKnowledgePointIdAsync(knowledgePointId);

        if (papers.Count == 0)
        {
            return;
        }

        foreach (var paper in papers)
        {
            paper.RemoveRulesByKnowledgePointId(knowledgePointId);
        }

        await PaperRepository.UpdateManyAsync(papers);
    }

    /// <summary>
    /// 校验随机组卷规则中的知识点均属于对应题库
    /// </summary>
    public virtual async Task ValidateKnowledgePointRulesAsync(
        IEnumerable<(Guid QuestionBankId, Guid KnowledgePointId)> rules)
    {
        List<(Guid QuestionBankId, Guid KnowledgePointId)> ruleList = rules.ToList();
        if (ruleList.Count == 0)
        {
            return;
        }

        List<Guid> knowledgePointIds = ruleList
            .Select(r => r.KnowledgePointId)
            .Distinct()
            .ToList();
        Dictionary<Guid, Guid> knowledgePointBankMap = (await KnowledgePointRepository.GetListAsync(kp => knowledgePointIds.Contains(kp.Id)))
            .ToDictionary(kp => kp.Id, kp => kp.QuestionBankId);

        foreach ((Guid questionBankId, Guid knowledgePointId) in ruleList)
        {
            if (!knowledgePointBankMap.TryGetValue(knowledgePointId, out Guid bankId) || bankId != questionBankId)
            {
                throw new BusinessException(ExamDomainErrorCodes.Papers.KnowledgePointNotInQuestionBank);
            }
        }
    }
}