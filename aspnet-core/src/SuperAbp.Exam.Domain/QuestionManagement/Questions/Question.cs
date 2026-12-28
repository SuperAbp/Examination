using SuperAbp.Exam.QuestionManagement.QuestionBanks.Events;
using SuperAbp.Exam.QuestionManagement.Questions.QuestionOptions;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace SuperAbp.Exam.QuestionManagement.Questions;

/// <summary>
/// 题目
/// </summary>
public class Question : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    protected Question()
    {
        Content = String.Empty;
    }

    [SetsRequiredMembers]
    protected internal Question(Guid id, Guid questionBankId, QuestionType questionType, string content) :
        base(id)
    {
        QuestionBankId = questionBankId;
        QuestionType = questionType;
        Content = content;

        Options = [];
    }

    public QuestionType QuestionType { get; private set; }

    /// <summary>
    /// 题干
    /// </summary>
    public string Content { get; internal set; }

    /// <summary>
    /// 解析
    /// </summary>
    public string? Analysis { get; set; }

    /// <summary>
    /// 所属题库
    /// </summary>
    public Guid QuestionBankId { get; set; }

    /// <summary>
    /// 固定顺序（仅填空题有效）
    /// </summary>
    public bool FixedOrder { get; set; }

    /// <summary>
    /// 答案数量（仅填空题非固定顺序有效）<see cref="FixedOrder"/>
    /// </summary>
    public int RequiredAnswerCount { get; set; }

    public Guid? TenantId { get; set; }

    public List<QuestionOption> Options { get; private set; }

    public Question AddOption(Guid optionId, string content, bool right, int sort = 0, string? analysis = null)
    {
        if (Options.Any(x => x.Content == content))
        {
            throw new QuestionOptionContentAlreadyExistException(content);
        }

        QuestionOption answer = new(optionId, Id, content, right, sort, analysis);
        Options.Add(answer);

        return this;
    }

    public Question UpdateOption(Guid optionId, string content, bool right, int sort, string? analysis)
    {
        if (Options.Any(a => a.Content == content && a.Id != optionId))
        {
            throw new QuestionOptionContentAlreadyExistException(content);
        }

        QuestionOption? answer = Options.SingleOrDefault(a => a.Id == optionId);
        if (answer is null)
        {
            throw new EntityNotFoundException(typeof(QuestionOption));
        }

        answer.Content = content;
        answer.Right = right;
        answer.Sort = sort;
        answer.Analysis = analysis;

        return this;
    }

    public Question RemoveOption(Guid answerId)
    {
        QuestionOption? answer = Options.SingleOrDefault(a => a.Id == answerId);
        if (answer is null)
        {
            throw new EntityNotFoundException(typeof(QuestionOption));
        }
        Options.Remove(answer);
        return this;
    }

    public void NotifyPreviousQuestionBankChanged(Guid oldQuestionBankId)
    {
        AddLocalEvent(new QuestionBankContentChangedEvent(oldQuestionBankId));
    }
}