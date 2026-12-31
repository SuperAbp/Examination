using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;

namespace SuperAbp.Exam.Mistakes;

public class MistakeListDto : AuditedEntityDto<Guid>
{
    public Guid QuestionId { get; set; }

    public Guid QuestionBankId { get; set; }

    public string QuestionBankTitle { get; set; } = string.Empty;

    public required string QuestionContent { get; set; }
    public int ErrorCount { get; set; }
    public required int QuestionType { get; set; }

    public IReadOnlyList<Guid> KnowledgePointIds { get; set; } = [];

    public IReadOnlyList<string> KnowledgePoints { get; set; } = [];
}