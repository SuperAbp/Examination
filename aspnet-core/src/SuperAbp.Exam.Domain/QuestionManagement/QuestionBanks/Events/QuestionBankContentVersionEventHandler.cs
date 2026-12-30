using System;
using System.Threading.Tasks;
using SuperAbp.Exam.KnowledgePoints;
using SuperAbp.Exam.QuestionManagement.QuestionKnowledgePoints;
using SuperAbp.Exam.QuestionManagement.Questions;
using SuperAbp.Exam.QuestionManagement.Questions.QuestionOptions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities.Events;
using Volo.Abp.EventBus;

namespace SuperAbp.Exam.QuestionManagement.QuestionBanks.Events;

public class QuestionBankContentVersionEventHandler(
    IQuestionBankRepository questionBankRepository,
    IQuestionRepository questionRepository)
    : ILocalEventHandler<EntityChangedEventData<Question>>,
      ILocalEventHandler<EntityChangedEventData<QuestionOption>>,
      ILocalEventHandler<EntityChangedEventData<QuestionKnowledgePoint>>,
      ILocalEventHandler<EntityChangedEventData<KnowledgePoint>>,
      ILocalEventHandler<QuestionBankContentChangedEvent>,
      ITransientDependency
{
    public async Task HandleEventAsync(EntityChangedEventData<Question> eventData)
    {
        await IncrementAsync(eventData.Entity.QuestionBankId);
    }

    public async Task HandleEventAsync(EntityChangedEventData<QuestionOption> eventData)
    {
        if (eventData.Entity.Question is not null)
        {
            await IncrementAsync(eventData.Entity.Question.QuestionBankId);
            return;
        }

        var question = await questionRepository.FindAsync(eventData.Entity.QuestionId, includeDetails: false);
        if (question is not null)
        {
            await IncrementAsync(question.QuestionBankId);
        }
    }

    public async Task HandleEventAsync(EntityChangedEventData<QuestionKnowledgePoint> eventData)
    {
        var question = await questionRepository.FindAsync(eventData.Entity.QuestionId, includeDetails: false);
        if (question is not null)
        {
            await IncrementAsync(question.QuestionBankId);
        }
    }

    public async Task HandleEventAsync(EntityChangedEventData<KnowledgePoint> eventData)
    {
        await IncrementAsync(eventData.Entity.QuestionBankId);
    }

    public async Task HandleEventAsync(QuestionBankContentChangedEvent eventData)
    {
        await IncrementAsync(eventData.QuestionBankId);
    }

    private async Task IncrementAsync(Guid questionBankId)
    {
        var bank = await questionBankRepository.FindAsync(questionBankId, includeDetails: false);
        if (bank is null || bank.IsDeleted)
        {
            return;
        }

        bank.IncrementContentVersion();
        await questionBankRepository.UpdateAsync(bank);
    }
}
