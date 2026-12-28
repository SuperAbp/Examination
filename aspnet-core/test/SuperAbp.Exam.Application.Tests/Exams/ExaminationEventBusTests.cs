using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using SuperAbp.Exam.Admin.ExamManagement.Exams;
using SuperAbp.Exam.ExamManagement.Exams;
using SuperAbp.Exam.ExamManagement.UserExams;
using SuperAbp.Exam.Jobs.SubmittedUserExam;
using SuperAbp.Exam.Notifications;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.Domain.Entities.Events.Distributed;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Modularity;
using Xunit;

namespace SuperAbp.Exam.Exams;

public abstract class ExaminationEventBusTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ExamTestData _testData;
    private readonly IExaminationAdminAppService _examinationAdminAppService;
    private readonly IExamRepository _examRepository;
    private readonly IUserExamRepository _userExamRepository;
    private readonly UserExamManager _userExamManager;
    private readonly INotificationRepository _notificationRepository;
    private readonly IDistributedEventBus _distributedEventBus;
    private readonly IBackgroundJobRepository _backgroundJobRepository;

    protected ExaminationEventBusTests()
    {
        _testData = GetRequiredService<ExamTestData>();
        _examinationAdminAppService = GetRequiredService<IExaminationAdminAppService>();
        _examRepository = GetRequiredService<IExamRepository>();
        _userExamRepository = GetRequiredService<IUserExamRepository>();
        _userExamManager = GetRequiredService<UserExamManager>();
        _notificationRepository = GetRequiredService<INotificationRepository>();
        _distributedEventBus = GetRequiredService<IDistributedEventBus>();
        _backgroundJobRepository = GetRequiredService<IBackgroundJobRepository>();
    }

    [Fact]
    public async Task CompleteAsync_Should_Create_Notification_And_Publish_Distributed_Notification_Event()
    {
        var examId = await InsertExamAsync("Rebus Grading Completion Exam", ExaminationStatus.Grading);

        await WithUnitOfWorkAsync(async () =>
        {
            var userExam = new UserExam(Guid.NewGuid(), examId, _testData.User1Id, isActive: true)
            {
                Status = UserExamStatus.Scored,
                TotalScore = 88,
                IsPassed = true
            };
            await _userExamRepository.InsertAsync(userExam, autoSave: true);
        });

        var receivedEvents = new ConcurrentBag<EntityCreatedEto<NotificationEto>>();
        using var subscription = _distributedEventBus.Subscribe<EntityCreatedEto<NotificationEto>>(eto =>
        {
            receivedEvents.Add(eto);
            return Task.CompletedTask;
        });

        await _examinationAdminAppService.CompleteAsync(examId);

        var updatedExam = await _examRepository.GetAsync(examId);
        updatedExam.Status.ShouldBe(ExaminationStatus.Completed);

        var notifications = await _notificationRepository.GetListAsync(n => n.RelatedEntityId == examId);
        notifications.Count.ShouldBe(1);
        notifications[0].ReceiverId.ShouldBe(_testData.User1Id);
        notifications[0].Type.ShouldBe(NotificationType.ExamScorePublished);

        receivedEvents.ShouldContain(e =>
            e.Entity.Id == notifications[0].Id &&
            e.Entity.ReceiverId == _testData.User1Id &&
            e.Entity.RelatedEntityId == examId &&
            e.Entity.Type == NotificationType.ExamScorePublished.Value);
    }

    [Fact]
    public async Task TerminateAsync_Should_Enqueue_SubmitUserExamJob()
    {
        var examId = await InsertExamAsync("Rebus Terminate Exam", ExaminationStatus.Published);

        await _examinationAdminAppService.TerminateAsync(examId);

        var updatedExam = await _examRepository.GetAsync(examId);
        updatedExam.Status.ShouldBe(ExaminationStatus.Grading);

        var waitingJobs = await _backgroundJobRepository.GetListAsync();
        var expectedJobName = BackgroundJobNameAttribute.GetName<SubmitUserExamArgs>();
        waitingJobs.ShouldContain(job =>
            job.JobName == expectedJobName &&
            job.JobArgs.Contains(examId.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SubmitUserExamAsync_Should_Publish_UserExamSubmittedEto_For_InProgress_Participants()
    {
        var examId = await InsertExamAsync("Rebus Submit UserExam Exam", ExaminationStatus.Grading);

        await WithUnitOfWorkAsync(async () =>
        {
            var inProgressUserExam = new UserExam(Guid.NewGuid(), examId, _testData.User1Id, isActive: true)
            {
                Status = UserExamStatus.InProgress
            };
            await _userExamRepository.InsertAsync(inProgressUserExam, autoSave: true);
        });

        var receivedEvents = new ConcurrentBag<UserExamSubmittedEto>();
        using var subscription = _distributedEventBus.Subscribe<UserExamSubmittedEto>(eto =>
        {
            receivedEvents.Add(eto);
            return Task.CompletedTask;
        });

        await WithUnitOfWorkAsync(async () =>
        {
            await _userExamManager.SubmitUserExamAsync(examId);
        });

        receivedEvents.Count.ShouldBe(1);
        receivedEvents.ShouldContain(e => e.UserId == _testData.User1Id);
    }

    private async Task<Guid> InsertExamAsync(string name, ExaminationStatus status)
    {
        var examId = Guid.NewGuid();

        await WithUnitOfWorkAsync(async () =>
        {
            var exam = new Examination(
                examId,
                _testData.Paper1Id,
                name,
                score: 100,
                passingScore: 60,
                totalTime: 60,
                answerMode: AnswerMode.All,
                randomOrderOfOption: false,
                manualReview: false,
                reviewMode: ReviewMode.Unified)
            {
                Status = status
            };
            await _examRepository.InsertAsync(exam, autoSave: true);
        });

        return examId;
    }
}
