using System;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;
using Xunit;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Tests;

[Collection(ExamAdminBlazorE2ECollection.Name)]
public class QuestionImportE2ETests
{
    private readonly ExamAdminBlazorE2EFixture _fixture;

    public QuestionImportE2ETests(ExamAdminBlazorE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Admin_Can_Batch_Import_Questions_Into_Target_Bank_And_Type()
    {
        var token = Guid.NewGuid().ToString("N");
        var stem1 = $"E2E Import Q1 {token}";
        var stem2 = $"E2E Import Q2 {token}";
        var batchText =
            $"1. {stem1}\n" +
            "A. Alpha\n" +
            "B. Beta\n" +
            "答案：A\n" +
            "解析：Import analysis 1\n\n" +
            $"2. {stem2}\n" +
            "A. Gamma\n" +
            "B. Delta\n" +
            "答案：B";

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/questions/import");
            await page.WaitForHeadingAsync("Import");

            await page.SelectDropdownOptionAsync("Question Bank", _fixture.TestData.QuestionBank2Title);
            await page.SelectDropdownOptionAsync("Question Type", "Single Choice");

            var contentInput = page.GetByLabel("Question Content");
            await contentInput.FillAsync(batchText);
            await contentInput.BlurAsync();

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit" }).ClickAsync();
            await page.WaitForVisibleTextAsync("Saved successfully");
            await page.WaitForHeadingAsync("Questions");

            await AssertQuestionInListAsync(page, stem1, _fixture.TestData.QuestionBank2Title, "Single Choice");
            await AssertQuestionInListAsync(page, stem2, _fixture.TestData.QuestionBank2Title, "Single Choice");
        }
    }

    [Fact]
    public async Task Import_Shows_Error_When_Required_Fields_Are_Missing()
    {
        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/questions/import");
            await page.WaitForHeadingAsync("Import");

            var submitButton = page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit" });

            // Wait for interactive circuit hydration by clicking Submit until validation snackbar appears
            await ClickSubmitUntilSnackbarAsync(page, submitButton, "The Question Bank field is required.");

            await page.SelectDropdownOptionAsync("Question Bank", _fixture.TestData.QuestionBank1Title);
            await submitButton.ClickAsync();
            await page.WaitForVisibleTextAsync("The Question Type field is required.");

            await page.SelectDropdownOptionAsync("Question Type", "Single Choice");
            await submitButton.ClickAsync();
            await page.WaitForVisibleTextAsync("The Question Content field is required.");

            page.Url.ShouldContain("/question-management/questions/import");
        }
    }

    [Fact]
    public async Task Import_Shows_Error_When_Content_Format_Is_Malformed()
    {
        var malformedContent =
            $"1. Malformed single choice {Guid.NewGuid():N}\n" +
            "A. Option A\n" +
            "B. Option B";

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/questions/import");
            await page.WaitForHeadingAsync("Import");

            await page.SelectDropdownOptionAsync("Question Bank", _fixture.TestData.QuestionBank1Title);
            await page.SelectDropdownOptionAsync("Question Type", "Single Choice");

            var contentInput = page.GetByLabel("Question Content");
            await contentInput.FillAsync(malformedContent);
            await contentInput.BlurAsync();

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit" }).ClickAsync();
            await page.WaitForVisibleTextAsync("Operation failed");
            page.Url.ShouldContain("/question-management/questions/import");
        }
    }

    private static async Task ClickSubmitUntilSnackbarAsync(IPage page, ILocator submitButton, string expectedText)
    {
        var snackbar = page.GetByText(expectedText).And(page.Locator(":visible")).First;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await submitButton.ClickAsync();
            try
            {
                await snackbar.WaitForAsync(new LocatorWaitForOptions { Timeout = 3000 });
                return;
            }
            catch (TimeoutException) when (attempt < 4)
            {
                // Blazor Web App interactive circuit may still be hydrating after SSR.
            }
        }
    }

    private static async Task AssertQuestionInListAsync(IPage page, string stem, string expectedBankTitle, string expectedTypeLabel)
    {
        await page.GetByLabel("Question Content").FillAsync(stem);
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Search" }).ClickAsync();

        var row = page.Locator("table tbody tr", new PageLocatorOptions { HasTextString = stem }).First;
        await row.WaitForAsync();
        var rowText = await row.InnerTextAsync();
        rowText.ShouldContain(expectedBankTitle);
        rowText.ShouldContain(expectedTypeLabel);
    }
}
