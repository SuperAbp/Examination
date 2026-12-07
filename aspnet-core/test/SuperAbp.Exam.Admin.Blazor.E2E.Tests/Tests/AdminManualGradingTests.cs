using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;
using SuperAbp.Exam.ExamManagement.Exams;
using SuperAbp.Exam.ExamManagement.UserExamQuestions;
using SuperAbp.Exam.ExamManagement.UserExams;
using Xunit;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Tests;

[Collection(ExamAdminBlazorE2ECollection.Name)]
public class AdminManualGradingTests
{
    private readonly ExamAdminBlazorE2EFixture _fixture;

    public AdminManualGradingTests(ExamAdminBlazorE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Unified_Review_Disallows_Submit_While_Published_And_Allows_Manual_Grading_When_Grading()
    {
        var publishedExamName = $"E2E-Unified-Published-{Guid.NewGuid():N}";
        var (_, publishedUserExamId) = await SeedExamWithUserExamAsync(
            publishedExamName,
            ReviewMode.Unified,
            ExaminationStatus.Published,
            "Unified published candidate answer");

        var gradingExamName = $"E2E-Unified-Grading-{Guid.NewGuid():N}";
        var (gradingExamId, gradingUserExamId) = await SeedExamWithUserExamAsync(
            gradingExamName,
            ReviewMode.Unified,
            ExaminationStatus.Grading,
            "Unified grading candidate answer");

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            // 1. Unified + Published: Submit button must NOT be shown.
            await page.GotoDomLoadedAsync($"/exam-management/user-exams/{publishedUserExamId}");
            await page.WaitForHeadingAsync($"{publishedExamName} - {_fixture.DefaultAdminIdentity.UserName}");
            await page.WaitForVisibleTextAsync("Unified published candidate answer");
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit", Exact = true }))
                .ToHaveCountAsync(0);

            // 2. Unified + Grading: walk from Exams list -> Exam Record -> UserExams -> Detail -> submit grading.
            await page.GotoDomLoadedAsync("/exam-management/exams");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await page.WaitForHeadingAsync("Exams");
            await page.WaitForButtonAsync("Search");
            await page.GetByLabel("Name").FillAsync(gradingExamName);
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Search", Exact = true }).ClickAsync();

            var examRow = page.Locator("tbody tr").Filter(new LocatorFilterOptions { HasText = gradingExamName });
            await Assertions.Expect(page.Locator("tbody tr")).ToHaveCountAsync(1);
            await Assertions.Expect(examRow).ToHaveCountAsync(1);
            await examRow.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Exam Record", Exact = true }).ClickAsync();

            await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex($"/exam-management/user-exam-users\\?examId={gradingExamId}"));
            var userRow = page.Locator("tbody tr").Filter(new LocatorFilterOptions { HasText = _fixture.DefaultAdminIdentity.UserName });
            await Assertions.Expect(userRow).ToHaveCountAsync(1);
            await userRow.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Exam Record", Exact = true }).ClickAsync();

            await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex($"/exam-management/user-exams\\?examId={gradingExamId}&userId={_fixture.DefaultAdminIdentity.UserId}"));
            var recordRow = page.Locator("tbody tr").Filter(new LocatorFilterOptions { HasText = "Submitted" });
            await Assertions.Expect(recordRow).ToHaveCountAsync(1);
            await recordRow.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Detail", Exact = true }).ClickAsync();

            await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex($"/exam-management/user-exams/{gradingUserExamId}"));
            await page.WaitForHeadingAsync($"{gradingExamName} - {_fixture.DefaultAdminIdentity.UserName}");
            await page.WaitForVisibleTextAsync("Unified grading candidate answer");

            await SubmitManualReviewAsync(page, isAnswer: true, score: "85", reason: "Unified manual review passed");

            // Return to UserExams list and verify updated status, score, and pass flag.
            await page.GotoDomLoadedAsync($"/exam-management/user-exams?examId={gradingExamId}&userId={_fixture.DefaultAdminIdentity.UserId}");
            var scoredRow = page.Locator("tbody tr").Filter(new LocatorFilterOptions { HasText = "Scored" });
            await Assertions.Expect(scoredRow).ToHaveCountAsync(1);
            await Assertions.Expect(scoredRow).ToContainTextAsync("85");
            await Assertions.Expect(scoredRow).ToContainTextAsync("Yes");
        }

        await AssertPersistedUserExamAsync(gradingUserExamId, 85, isPassed: true, expectedRight: true, "Unified manual review passed");
    }

    [Fact]
    public async Task RealTime_Review_Disallows_InProgress_And_Allows_Manual_Grading_When_Published_And_When_Grading()
    {
        var inProgressExamName = $"E2E-RealTime-InProgress-{Guid.NewGuid():N}";
        var (_, inProgressUserExamId) = await SeedExamWithUserExamAsync(
            inProgressExamName,
            ReviewMode.RealTime,
            ExaminationStatus.Published,
            "RealTime in-progress candidate answer",
            submitUserExam: false);

        var completedExamName = $"E2E-RealTime-Completed-{Guid.NewGuid():N}";
        var (_, completedUserExamId) = await SeedExamWithUserExamAsync(
            completedExamName,
            ReviewMode.RealTime,
            ExaminationStatus.Completed,
            "RealTime completed candidate answer");

        var publishedExamName = $"E2E-RealTime-Published-{Guid.NewGuid():N}";
        var (publishedExamId, publishedUserExamId) = await SeedExamWithUserExamAsync(
            publishedExamName,
            ReviewMode.RealTime,
            ExaminationStatus.Published,
            "RealTime published candidate answer");

        var gradingExamName = $"E2E-RealTime-Grading-{Guid.NewGuid():N}";
        var (gradingExamId, gradingUserExamId) = await SeedExamWithUserExamAsync(
            gradingExamName,
            ReviewMode.RealTime,
            ExaminationStatus.Grading,
            "RealTime grading candidate answer");

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            // 0a. RealTime + Published + InProgress UserExam: blocked from review (Unfinished) and Submit button must NOT be shown.
            await page.GotoDomLoadedAsync($"/exam-management/user-exams/{inProgressUserExamId}");
            await page.WaitForVisibleTextAsync("Operation failed");
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit", Exact = true }))
                .ToHaveCountAsync(0);

            // 0b. RealTime + Completed + Submitted UserExam: detail renders, but Submit button must NOT be shown.
            await page.GotoDomLoadedAsync($"/exam-management/user-exams/{completedUserExamId}");
            await page.WaitForHeadingAsync($"{completedExamName} - {_fixture.DefaultAdminIdentity.UserName}");
            await page.WaitForVisibleTextAsync("RealTime completed candidate answer");
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit", Exact = true }))
                .ToHaveCountAsync(0);

            // 1. RealTime + Published + Submitted UserExam: Submit is allowed -> grade 75 (passed).
            await page.GotoDomLoadedAsync($"/exam-management/user-exams/{publishedUserExamId}");
            await page.WaitForHeadingAsync($"{publishedExamName} - {_fixture.DefaultAdminIdentity.UserName}");
            await page.WaitForVisibleTextAsync("RealTime published candidate answer");

            await SubmitManualReviewAsync(page, isAnswer: true, score: "75", reason: "RealTime published review");

            await page.GotoDomLoadedAsync($"/exam-management/user-exams?examId={publishedExamId}&userId={_fixture.DefaultAdminIdentity.UserId}");
            var publishedScoredRow = page.Locator("tbody tr").Filter(new LocatorFilterOptions { HasText = "Scored" });
            await Assertions.Expect(publishedScoredRow).ToHaveCountAsync(1);
            await Assertions.Expect(publishedScoredRow).ToContainTextAsync("75");
            await Assertions.Expect(publishedScoredRow).ToContainTextAsync("Yes");

            // 2. RealTime + Grading: Submit is allowed -> grade 40 (not passed).
            await page.GotoDomLoadedAsync($"/exam-management/user-exams/{gradingUserExamId}");
            await page.WaitForHeadingAsync($"{gradingExamName} - {_fixture.DefaultAdminIdentity.UserName}");
            await page.WaitForVisibleTextAsync("RealTime grading candidate answer");

            await SubmitManualReviewAsync(page, isAnswer: false, score: "40", reason: "RealTime grading review");

            await page.GotoDomLoadedAsync($"/exam-management/user-exams?examId={gradingExamId}&userId={_fixture.DefaultAdminIdentity.UserId}");
            var gradingScoredRow = page.Locator("tbody tr").Filter(new LocatorFilterOptions { HasText = "Scored" });
            await Assertions.Expect(gradingScoredRow).ToHaveCountAsync(1);
            await Assertions.Expect(gradingScoredRow).ToContainTextAsync("40");
            await Assertions.Expect(gradingScoredRow).ToContainTextAsync("No");
        }

        await AssertPersistedUserExamAsync(publishedUserExamId, 75, isPassed: true, expectedRight: true, "RealTime published review");
        await AssertPersistedUserExamAsync(gradingUserExamId, 40, isPassed: false, expectedRight: false, "RealTime grading review");
    }

    private static async Task SubmitManualReviewAsync(IPage page, bool isAnswer, string score, string reason)
    {
        var submitButton = page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit", Exact = true });
        await Assertions.Expect(submitButton).ToBeVisibleAsync();

        var isAnswerSwitch = page.GetByLabel("Is Answer");
        if (isAnswer)
        {
            await isAnswerSwitch.CheckAsync();
        }
        else
        {
            await isAnswerSwitch.UncheckAsync();
        }

        var scoreInput = page.GetByLabel("Score");
        await scoreInput.FillAsync(score);
        await scoreInput.BlurAsync();

        var reasonInput = page.GetByLabel("Reason");
        await reasonInput.FillAsync(reason);
        await reasonInput.BlurAsync();

        await submitButton.ClickAsync();

        await page.WaitForVisibleTextAsync("Submitted successfully");
        await Assertions.Expect(submitButton).ToHaveCountAsync(0);
    }

    private async Task<(Guid ExamId, Guid UserExamId)> SeedExamWithUserExamAsync(
        string examName,
        ReviewMode reviewMode,
        ExaminationStatus examStatus,
        string candidateAnswer,
        bool submitUserExam = true)
    {
        using var scope = _fixture.Host.Services.CreateScope();
        var examRepository = scope.ServiceProvider.GetRequiredService<IExamRepository>();
        var userExamRepository = scope.ServiceProvider.GetRequiredService<IUserExamRepository>();

        var exam = new Examination(
            Guid.NewGuid(),
            _fixture.TestData.Paper1Id,
            examName,
            100,
            60,
            60,
            AnswerMode.All,
            false,
            true,
            reviewMode)
        {
            Status = examStatus
        };
        await examRepository.InsertAsync(exam, autoSave: true);

        var userExamId = Guid.NewGuid();
        var sectionId = Guid.NewGuid();
        var userExam = new UserExam(userExamId, exam.Id, _fixture.DefaultAdminIdentity.UserId, isActive: true);
        userExam.Start(DateTime.Now.AddMinutes(-15));

        var section = new UserExamSection(sectionId, userExamId, Guid.NewGuid(), "Fill In The Blanks Section", 100, 100, 1, 1);
        var question = new UserExamQuestion(Guid.NewGuid(), sectionId, _fixture.TestData.Question14Id, 100, 1)
        {
            Answers = candidateAnswer,
            QuestionReviews = []
        };
        section.AddQuestion(question);
        userExam.AddSection(section);
        if (submitUserExam)
        {
            userExam.Submit(requireManualReview: true);
        }

        await userExamRepository.InsertAsync(userExam, autoSave: true);
        return (exam.Id, userExamId);
    }

    private async Task AssertPersistedUserExamAsync(
        Guid userExamId,
        decimal expectedScore,
        bool isPassed,
        bool expectedRight,
        string expectedReason)
    {
        using var scope = _fixture.Host.Services.CreateScope();
        var userExamRepository = scope.ServiceProvider.GetRequiredService<IUserExamRepository>();
        var userExam = await userExamRepository.GetAsync(userExamId);

        userExam.Status.ShouldBe(UserExamStatus.Scored);
        userExam.TotalScore.ShouldBe(expectedScore);
        userExam.IsPassed.ShouldBe(isPassed);

        var reviewedQuestion = userExam.Sections.SelectMany(s => s.Questions).Single();
        reviewedQuestion.Right.ShouldBe(expectedRight);
        reviewedQuestion.Score.ShouldBe(expectedScore);
        reviewedQuestion.Reason.ShouldBe(expectedReason);
    }
}
