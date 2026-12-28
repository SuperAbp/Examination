using System;

namespace SuperAbp.Exam.QuestionManagement.QuestionBanks.Events;

public class QuestionBankContentChangedEvent(Guid questionBankId)
{
    public Guid QuestionBankId { get; } = questionBankId;
}
