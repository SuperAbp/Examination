using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;
using SuperAbp.Exam.ExamManagement.Exams;
using Xunit;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Tests;

[Collection(ExamAdminBlazorE2ECollection.Name)]
public class AdminExamLifecycleTests
{
    private readonly ExamAdminBlazorE2EFixture _fixture;

    public AdminExamLifecycleTests(ExamAdminBlazorE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Exam_Status_Actions_Follow_Rules_And_Transition_Through_Full_Lifecycle()
    {
        var examName = $"E2E-Lifecycle-{Guid.NewGuid():N}";
        await SeedExaminationAsync(examName, ExaminationStatus.Draft);

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            var row = await OpenExamsAndFilterByNameAsync(page, examName);

            // Draft: Publish & Delete visible; Terminate, Complete, Cancel, Invalidate, Exam Record hidden.
            await Assertions.Expect(row).ToContainTextAsync("Draft");
            await Assertions.Expect(RowButton(row, "Publish")).ToBeVisibleAsync();
            await Assertions.Expect(RowButton(row, "Delete")).ToBeVisibleAsync();
            await Assertions.Expect(RowButton(row, "Terminate")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Complete")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Cancel")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Invalidate")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Exam Record")).ToHaveCountAsync(0);

            // Draft -> Published ("In Progress")
            await RowButton(row, "Publish").ClickAsync();
            await Assertions.Expect(row).ToContainTextAsync("In Progress");
            await Assertions.Expect(RowButton(row, "Terminate")).ToBeVisibleAsync();
            await Assertions.Expect(RowButton(row, "Cancel")).ToBeVisibleAsync();
            await Assertions.Expect(RowButton(row, "Exam Record")).ToBeVisibleAsync();
            await Assertions.Expect(RowButton(row, "Publish")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Delete")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Complete")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Invalidate")).ToHaveCountAsync(0);

            // Published -> Grading
            await RowButton(row, "Terminate").ClickAsync();
            await Assertions.Expect(row).ToContainTextAsync("Grading");
            await Assertions.Expect(RowButton(row, "Complete")).ToBeVisibleAsync();
            await Assertions.Expect(RowButton(row, "Exam Record")).ToBeVisibleAsync();
            await Assertions.Expect(RowButton(row, "Publish")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Delete")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Terminate")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Cancel")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Invalidate")).ToHaveCountAsync(0);

            // Grading -> Completed
            await RowButton(row, "Complete").ClickAsync();
            await Assertions.Expect(row).ToContainTextAsync("Completed");
            await Assertions.Expect(RowButton(row, "Invalidate")).ToBeVisibleAsync();
            await Assertions.Expect(RowButton(row, "Exam Record")).ToBeVisibleAsync();
            await Assertions.Expect(RowButton(row, "Publish")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Delete")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Terminate")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Cancel")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Complete")).ToHaveCountAsync(0);

            // Completed -> Invalid
            await RowButton(row, "Invalidate").ClickAsync();
            await Assertions.Expect(row).ToContainTextAsync("Invalid");
            await Assertions.Expect(RowButton(row, "Exam Record")).ToBeVisibleAsync();
            await Assertions.Expect(RowButton(row, "Publish")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Delete")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Terminate")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Cancel")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Complete")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Invalidate")).ToHaveCountAsync(0);
        }
    }

    [Fact]
    public async Task Published_Exam_Can_Be_Cancelled_And_Hides_Status_Actions()
    {
        var examName = $"E2E-Cancel-{Guid.NewGuid():N}";
        await SeedExaminationAsync(examName, ExaminationStatus.Published);

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            var row = await OpenExamsAndFilterByNameAsync(page, examName);

            await Assertions.Expect(row).ToContainTextAsync("In Progress");
            await Assertions.Expect(RowButton(row, "Cancel")).ToBeVisibleAsync();

            await RowButton(row, "Cancel").ClickAsync();
            await Assertions.Expect(row).ToContainTextAsync("Cancelled");
            await Assertions.Expect(RowButton(row, "Cancel")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Terminate")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Publish")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Complete")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Invalidate")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Delete")).ToHaveCountAsync(0);
            await Assertions.Expect(RowButton(row, "Exam Record")).ToHaveCountAsync(0);
        }
    }

    [Fact]
    public async Task Draft_Exam_Can_Be_Deleted_From_List()
    {
        var examName = $"E2E-Delete-{Guid.NewGuid():N}";
        var examId = await SeedExaminationAsync(examName, ExaminationStatus.Draft);

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            var row = await OpenExamsAndFilterByNameAsync(page, examName);

            await Assertions.Expect(row).ToContainTextAsync("Draft");
            await RowButton(row, "Delete").ClickAsync();

            var dialog = page.GetByRole(AriaRole.Dialog);
            await Assertions.Expect(dialog).ToBeVisibleAsync();
            await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Delete", Exact = true }).ClickAsync();

            await Assertions.Expect(row).ToHaveCountAsync(0);
        }

        using var scope = _fixture.Host.Services.CreateScope();
        var examRepository = scope.ServiceProvider.GetRequiredService<IExamRepository>();
        var deletedExam = await examRepository.FindAsync(examId);
        deletedExam.ShouldBeNull();
    }

    private async Task<Guid> SeedExaminationAsync(string name, ExaminationStatus status)
    {
        using var scope = _fixture.Host.Services.CreateScope();
        var examRepository = scope.ServiceProvider.GetRequiredService<IExamRepository>();
        var exam = new Examination(
            Guid.NewGuid(),
            _fixture.TestData.Paper1Id,
            name,
            100,
            60,
            60,
            AnswerMode.All,
            false,
            true,
            ReviewMode.Unified)
        {
            Status = status
        };
        await examRepository.InsertAsync(exam, autoSave: true);
        return exam.Id;
    }

    private static async Task<ILocator> OpenExamsAndFilterByNameAsync(IPage page, string examName)
    {
        await page.GotoDomLoadedAsync("/exam-management/exams");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.WaitForHeadingAsync("Exams");
        await page.WaitForButtonAsync("Search");

        var nameInput = page.GetByLabel("Name");
        await nameInput.FillAsync(examName);
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Search", Exact = true }).ClickAsync();

        var row = page.Locator("tbody tr").Filter(new LocatorFilterOptions { HasText = examName });
        await Assertions.Expect(page.Locator("tbody tr")).ToHaveCountAsync(1);
        await Assertions.Expect(row).ToHaveCountAsync(1);
        return row;
    }

    private static ILocator RowButton(ILocator row, string name)
    {
        return row.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = name, Exact = true });
    }
}
