using System.Collections.Generic;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor.E2E.Auth;
using SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;
using SuperAbp.Exam.Permissions;
using Xunit;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Tests;

[Collection(ExamAdminBlazorE2ECollection.Name)]
public class AdminPermissionSwitchingTests
{
    private readonly ExamAdminBlazorE2EFixture _fixture;

    public AdminPermissionSwitchingTests(ExamAdminBlazorE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task User_With_QuestionBanks_ReadOnly_Permission_Sees_List_Without_Create_Button_And_Hides_Unauthorized_Menus()
    {
        var identity = TestAuthIdentity.WithPermissions(
            "e2e-questionbank-reader",
            ExamPermissions.QuestionBanks.Default);

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync(identity);
        await using (context)
        {
            await page.GotoDomLoadedAsync("/");

            // Only Question Banks nav link should be rendered in the menu; unauthorized links are filtered out.
            await page.WaitForVisibleTextAsync("Question Management");
            (await page.Locator("a[href='/question-management/question-banks']").CountAsync()).ShouldBeGreaterThan(0);
            (await page.Locator("a[href='/paper-management/papers']").CountAsync()).ShouldBe(0);
            (await page.Locator("a[href='/exam-management/exams']").CountAsync()).ShouldBe(0);
            (await page.Locator("a[href='/question-management/knowledge-points']").CountAsync()).ShouldBe(0);

            // Question Banks list page loads seeded data, but Create and Manage Knowledge Points buttons are hidden.
            await page.GotoDomLoadedAsync("/question-management/question-banks");

            await page.WaitForHeadingAsync("Question Banks");
            await page.WaitForVisibleTextAsync(_fixture.TestData.QuestionBank1Title);
            (await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "New Question Bank" }).CountAsync()).ShouldBe(0);
            (await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Manage Knowledge Points" }).CountAsync()).ShouldBe(0);

            // Verify ABP application-configuration reports exact granted policies for this test identity.
            var configResponse = await context.APIRequest.GetAsync("/api/abp/application-configuration");
            configResponse.Ok.ShouldBeTrue();
            using var configDoc = JsonDocument.Parse(await configResponse.TextAsync());
            var grantedPolicies = configDoc.RootElement.GetProperty("auth").GetProperty("grantedPolicies");
            grantedPolicies.TryGetProperty(ExamPermissions.QuestionBanks.Default, out var qbDefault).ShouldBeTrue();
            qbDefault.GetBoolean().ShouldBeTrue();
            grantedPolicies.TryGetProperty(ExamPermissions.QuestionBanks.Create, out _).ShouldBeFalse();
            grantedPolicies.TryGetProperty(ExamPermissions.KnowledgePoints.Default, out _).ShouldBeFalse();
        }
    }

    [Fact]
    public async Task User_With_KnowledgePoints_Permission_Can_Open_KnowledgePoints_And_Cannot_See_QuestionBanks_Menu()
    {
        var identity = TestAuthIdentity.WithPermissions(
            "e2e-knowledgepoint-reader",
            ExamPermissions.KnowledgePoints.Default);

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync(identity);
        await using (context)
        {
            await page.GotoDomLoadedAsync("/");

            // Only Knowledge Points nav link should be rendered under Question Management; Question Banks link is filtered out.
            await page.WaitForVisibleTextAsync("Question Management");
            (await page.Locator("a[href='/question-management/knowledge-points']").CountAsync()).ShouldBeGreaterThan(0);
            (await page.Locator("a[href='/question-management/question-banks']").CountAsync()).ShouldBe(0);

            // Knowledge Points page loads seeded data from SQLite In-Memory.
            await page.GotoDomLoadedAsync("/question-management/knowledge-points");

            await page.WaitForHeadingAsync("Knowledge Points");
            await page.WaitForVisibleTextAsync(_fixture.TestData.KnowledgePoint1Name);

            // Navigating to the unauthorized Question Banks route must be actively denied (redirected to AccessDenied)
            // rather than silently passing before hydration, and the backing API must return 403 Forbidden.
            var unauthorizedPageResponse = await page.GotoDomLoadedAsync("/question-management/question-banks");
            unauthorizedPageResponse.ShouldNotBeNull();
            unauthorizedPageResponse.Ok.ShouldBeFalse();
            page.Url.ShouldContain("/Account/AccessDenied");
            (await page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Question Banks" }).CountAsync()).ShouldBe(0);

            var apiResponse = await context.APIRequest.GetAsync(
                "/api/app/question-bank-admin",
                new APIRequestContextOptions
                {
                    Headers = new Dictionary<string, string>
                    {
                        ["X-Requested-With"] = "XMLHttpRequest"
                    }
                });
            apiResponse.Status.ShouldBe((int)HttpStatusCode.Forbidden);
        }
    }
}
