using System;

namespace SuperAbp.Exam.Admin.KnowledgePoints;

public class GetKnowledgePointsInput
{
    public Guid? QuestionBankId { get; set; }

    public string? Name { get; set; }
}