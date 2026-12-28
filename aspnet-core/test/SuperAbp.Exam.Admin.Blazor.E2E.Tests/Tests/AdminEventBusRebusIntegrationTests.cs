using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor.E2E.Auth;
using SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;
using SuperAbp.Exam.Admin.Blazor.E2E.Host;
using SuperAbp.Exam.Admin.ExamManagement.Exams;
using SuperAbp.Exam.ExamManagement.Exams;
using SuperAbp.Exam.ExamManagement.UserExams;
using SuperAbp.Exam.Notifications;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.EventBus.Rebus;
using Volo.Abp.Security.Claims;
using Volo.Abp.Uow;
using Xunit;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Tests;

[Collection(ExamAdminBlazorE2ECollection.Name)]
public class AdminEventBusRebusIntegrationTests
{
    private readonly ExamAdminBlazorE2EFixture _fixture;

    public AdminEventBusRebusIntegrationTests(ExamAdminBlazorE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task CompleteAsync_Should_Publish_Notification_Event_Through_RebusDistributedEventBus()
    {
        using var scope = _fixture.Host.Services.CreateScope();
        var serviceProvider = scope.ServiceProvider;

        var distributedEventBus = serviceProvider.GetRequiredService<IDistributedEventBus>();
        distributedEventBus.ShouldBeOfType<RebusDistributedEventBus>();

        var unitOfWorkManager = serviceProvider.GetRequiredService<IUnitOfWorkManager>();
        var examRepository = serviceProvider.GetRequiredService<IExamRepository>();
        var userExamRepository = serviceProvider.GetRequiredService<IUserExamRepository>();
        var notificationRepository = serviceProvider.GetRequiredService<INotificationRepository>();
        var examinationAdminAppService = serviceProvider.GetRequiredService<IExaminationAdminAppService>();
        var currentPrincipalAccessor = serviceProvider.GetRequiredService<ICurrentPrincipalAccessor>();
        var collector = serviceProvider.GetRequiredService<RebusNotificationEventCollector>();

        var examId = Guid.NewGuid();
        var participantUserId = _fixture.TestData.User1Id;

        using (var setupUow = unitOfWorkManager.Begin(requiresNew: true))
        {
            var exam = new Examination(
                examId,
                _fixture.TestData.Paper1Id,
                "Admin Host Rebus Integration Exam",
                score: 100,
                passingScore: 60,
                totalTime: 60,
                answerMode: AnswerMode.All,
                randomOrderOfOption: false,
                manualReview: false,
                reviewMode: ReviewMode.Unified)
            {
                Status = ExaminationStatus.Grading
            };
            await examRepository.InsertAsync(exam, autoSave: true);

            var userExam = new UserExam(Guid.NewGuid(), examId, participantUserId, isActive: true)
            {
                Status = UserExamStatus.Scored,
                TotalScore = 92,
                IsPassed = true
            };
            await userExamRepository.InsertAsync(userExam, autoSave: true);

            await setupUow.CompleteAsync();
        }

        var adminPrincipal = BuildPrincipal(_fixture.DefaultAdminIdentity);
        using (currentPrincipalAccessor.Change(adminPrincipal))
        {
            await examinationAdminAppService.CompleteAsync(examId);
        }

        var updatedExam = await examRepository.GetAsync(examId);
        updatedExam.Status.ShouldBe(ExaminationStatus.Completed);

        var notifications = await notificationRepository.GetListAsync(n => n.RelatedEntityId == examId);
        notifications.Count.ShouldBe(1);
        var notification = notifications[0];
        notification.ReceiverId.ShouldBe(participantUserId);
        notification.Type.ShouldBe(NotificationType.ExamScorePublished);

        var receivedEvent = await collector.WaitForAsync(
            e => e.Entity.Id == notification.Id && e.Entity.RelatedEntityId == examId,
            TimeSpan.FromSeconds(10));

        receivedEvent.ShouldNotBeNull();
        receivedEvent.Entity.Id.ShouldBe(notification.Id);
        receivedEvent.Entity.ReceiverId.ShouldBe(participantUserId);
        receivedEvent.Entity.RelatedEntityId.ShouldBe(examId);
        receivedEvent.Entity.Type.ShouldBe(NotificationType.ExamScorePublished.Value);
    }

    private static ClaimsPrincipal BuildPrincipal(TestAuthIdentity identity)
    {
        var claims = new List<Claim>
        {
            new(AbpClaimTypes.UserId, identity.UserId.ToString()),
            new(AbpClaimTypes.UserName, identity.UserName),
            new(AbpClaimTypes.Email, identity.Email),
            new(ClaimTypes.NameIdentifier, identity.UserId.ToString()),
            new(ClaimTypes.Name, identity.UserName)
        };

        foreach (var role in identity.Roles)
        {
            claims.Add(new Claim(AbpClaimTypes.Role, role));
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        return new ClaimsPrincipal(
            new ClaimsIdentity(
                claims,
                authenticationType: TestAuthDefaults.AuthenticationScheme,
                nameType: AbpClaimTypes.UserName,
                roleType: AbpClaimTypes.Role));
    }
}
