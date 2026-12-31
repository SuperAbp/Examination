using System;
using System.Collections.Generic;

namespace SuperAbp.Exam.QuestionManagement.QuestionBanks;

public class QuestionBankKnowledgePointNodeDto
{
    public Guid Id { get; set; }

    public Guid? ParentId { get; set; }

    public required string Name { get; set; }

    public int QuestionCount { get; set; }

    public int TrainedCount { get; set; }

    public List<QuestionBankKnowledgePointNodeDto> Children { get; set; } = [];
}
