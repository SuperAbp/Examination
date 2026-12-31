using System;

namespace SuperAbp.Exam.QuestionManagement.QuestionBanks;

public class PracticeQuestionBankSummaryDto
{
    public Guid Id { get; set; }

    public required string Title { get; set; }

    public int QuestionCount { get; set; }
}
