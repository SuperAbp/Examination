using System.Threading.Tasks;
using Microsoft.Playwright;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;
using Xunit;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Tests;

[Collection(ExamAdminBlazorE2ECollection.Name)]
public class AdminSmokeTests
{
    private readonly ExamAdminBlazorE2EFixture _fixture;

    public AdminSmokeTests(ExamAdminBlazorE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Admin_Can_Open_Home_See_Main_Navigation_Menu_And_Load_QuestionBanks_List()
    {
        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/");

            // Authenticated admin should see the full main navigation menu and should not see the unauthenticated Login CTA.
            await page.WaitForVisibleTextAsync("Home");
            await page.WaitForVisibleTextAsync("Question Management");
            await page.WaitForVisibleTextAsync("Paper Management");
            await page.WaitForVisibleTextAsync("Exam Management");
            await page.WaitForVisibleTextAsync("System");
            await page.WaitForVisibleTextAsync("Administration");

            var loginButtonCount = await page.Locator("a[href='/Account/Login']").CountAsync();
            loginButtonCount.ShouldBe(0);

            // Navigate to the Question Banks list page and verify seeded data renders from SQLite In-Memory.
            await page.GotoDomLoadedAsync("/question-management/question-banks");

            await page.WaitForHeadingAsync("Question Banks");
            await page.WaitForButtonAsync("New Question Bank");
            await page.WaitForVisibleTextAsync(_fixture.TestData.QuestionBank1Title);
            await page.WaitForVisibleTextAsync(_fixture.TestData.QuestionBank2Title);
        }
    }
}
