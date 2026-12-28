using SuperAbp.Exam.MistakesReviews.Events;
using System;
using System.ComponentModel.DataAnnotations.Schema;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace SuperAbp.Exam.TrainingManagement;

/// <summary>
/// 训练
/// </summary>
public class Training : AggregateRoot<Guid>, IHasCreationTime, IHasModificationTime, IMultiTenant
{
    protected Training()
    { }

    public Training(Guid id, Guid userId, Guid questionBankId, Guid questionId, TrainingSource trainingSource) : base(id)
    {
        UserId = userId;
        QuestionBankId = questionBankId;
        QuestionId = questionId;
        TrainingSource = trainingSource;
    }

    public Guid UserId { get; set; }

    /// <summary>
    /// 题库Id
    /// </summary>
    public Guid QuestionBankId { get; set; }

    /// <summary>
    /// 题目Id
    /// </summary>
    public Guid QuestionId { get; set; }

    public bool Right { get; internal set; }

    public TrainingSource TrainingSource { get; set; }

    public DateTime CreationTime { get; set; }

    public DateTime? LastModificationTime { get; set; }

    [NotMapped]
    public bool HasExplicitModificationTime { get; private set; }

    public void SetRight(bool right)
    {
        Right = right;
        HasExplicitModificationTime = false;
        AddLocalEvent(new AnsweredQuestionEvent(QuestionId, UserId, right));
    }

    public void ApplySyncedState(bool right, DateTime modifiedAt)
    {
        Right = right;
        LastModificationTime = modifiedAt;
        HasExplicitModificationTime = true;
    }

    public Guid? TenantId { get; set; }
}