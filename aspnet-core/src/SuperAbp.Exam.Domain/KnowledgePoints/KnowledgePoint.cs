using System;
using System.Diagnostics.CodeAnalysis;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace SuperAbp.Exam.KnowledgePoints;

/// <summary>
/// 知识点
/// </summary>
public class KnowledgePoint : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    protected KnowledgePoint()
    {
        Name = String.Empty;
    }

    [SetsRequiredMembers]
    public KnowledgePoint(Guid id, Guid questionBankId, string name, Guid? parentId = null)
        : base(id)
    {
        if (questionBankId == Guid.Empty)
        {
            throw new ArgumentException("QuestionBankId cannot be empty.", nameof(questionBankId));
        }

        QuestionBankId = questionBankId;
        ParentId = parentId;
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), KnowledgePointConsts.MaxNameLength);
    }

    public Guid QuestionBankId { get; protected set; }

    public Guid? ParentId { get; internal set; }

    public string Name { get; internal set; }

    public Guid? TenantId { get; set; }
}