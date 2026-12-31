using System;
using Volo.Abp.Application.Dtos;

namespace SuperAbp.Exam.Mistakes;

public class GetMistakesInput : PagedAndSortedResultRequestDto
{
    public int? QuestionType { get; set; }

    public string? QuestionContent { get; set; }

    public Guid? QuestionBankId { get; set; }

    public Guid? KnowledgePointId { get; set; }
}