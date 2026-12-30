using System;

namespace SuperAbp.Exam.Admin.KnowledgePoints;

public class KnowledgePointCreateDto : KnowledgePointCreateOrUpdateDtoBase
{
    public Guid QuestionBankId { get; set; }
}