using System;
using System.Diagnostics.CodeAnalysis;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace SuperAbp.Exam.QuestionManagement.QuestionBanks;

/// <summary>
/// 题库
/// </summary>
public class QuestionBank : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    protected QuestionBank()
    { Title = String.Empty; }

    [SetsRequiredMembers]
    protected internal QuestionBank(Guid id, string title) : base(id)
    {
        Title = title;
    }

    /// <summary>
    /// 标题
    /// </summary>
    public string Title { get; internal set; }

    /// <summary>
    /// 备注
    /// </summary>
    public string? Remark { get; set; }

    /// <summary>
    /// 内容版本号（题库及所属题目/选项/知识点变更时递增）
    /// </summary>
    public long ContentVersion { get; protected set; } = 1;

    public Guid? TenantId { get; set; }

    public void IncrementContentVersion()
    {
        ContentVersion++;
    }
}