using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor.E2E.Auth;
using SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;
using SuperAbp.Exam.Permissions;
using SuperAbp.Exam.QuestionManagement.Questions;
using Xunit;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Tests;

[Collection(ExamAdminBlazorE2ECollection.Name)]
public class QuestionManagementPermissionE2ETests
{
    private readonly ExamAdminBlazorE2EFixture _fixture;

    public QuestionManagementPermissionE2ETests(ExamAdminBlazorE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task User_With_Only_Questions_Default_Can_View_List_Without_Auxiliary_Permissions_And_Is_Denied_Create_Edit_Import()
    {
        var identity = TestAuthIdentity.WithPermissions(
            "e2e-question-readonly",
            ExamPermissions.Questions.Default);

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync(identity);
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/questions");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

            await page.WaitForHeadingAsync("Questions");
            await page.WaitForButtonAsync("Search");
            await page.GetByLabel("Question Content").FillAsync(_fixture.TestData.Question11Content);
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Search", Exact = true }).ClickAsync();
            await page.WaitForVisibleTextAsync(_fixture.TestData.Question11Content);
            (await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "New Question" }).CountAsync()).ShouldBe(0);
            (await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Import" }).CountAsync()).ShouldBe(0);

            var createPageResponse = await page.GotoDomLoadedAsync("/question-management/questions/edit");
            createPageResponse.ShouldNotBeNull();
            createPageResponse.Ok.ShouldBeFalse();
            page.Url.ShouldContain("/Account/AccessDenied");

            var editPageResponse = await page.GotoDomLoadedAsync($"/question-management/questions/edit/{_fixture.TestData.Question11Id}");
            editPageResponse.ShouldNotBeNull();
            editPageResponse.Ok.ShouldBeFalse();
            page.Url.ShouldContain("/Account/AccessDenied");

            var importPageResponse = await page.GotoDomLoadedAsync("/question-management/questions/import");
            importPageResponse.ShouldNotBeNull();
            importPageResponse.Ok.ShouldBeFalse();
            page.Url.ShouldContain("/Account/AccessDenied");

            var headers = new Dictionary<string, string>
            {
                ["X-Requested-With"] = "XMLHttpRequest"
            };

            var createApiResponse = await context.APIRequest.PostAsync(
                "/api/question-management/question",
                new APIRequestContextOptions
                {
                    Headers = headers,
                    DataObject = new
                    {
                        questionBankId = _fixture.TestData.QuestionBank1Id,
                        questionType = QuestionType.SingleSelect.Value,
                        content = "Forbidden create"
                    }
                });
            createApiResponse.Status.ShouldBe((int)HttpStatusCode.Forbidden);

            var updateApiResponse = await context.APIRequest.PutAsync(
                $"/api/question-management/question/{_fixture.TestData.Question11Id}",
                new APIRequestContextOptions
                {
                    Headers = headers,
                    DataObject = new
                    {
                        questionBankId = _fixture.TestData.QuestionBank1Id,
                        content = "Forbidden update"
                    }
                });
            updateApiResponse.Status.ShouldBe((int)HttpStatusCode.Forbidden);

            var importApiResponse = await context.APIRequest.PostAsync(
                "/api/question-management/question/import",
                new APIRequestContextOptions
                {
                    Headers = headers,
                    DataObject = new
                    {
                        questionBankId = _fixture.TestData.QuestionBank1Id,
                        questionType = QuestionType.SingleSelect.Value,
                        content = "1. Forbidden import\nA. Opt1\nB. Opt2\n答案：A"
                    }
                });
            importApiResponse.Status.ShouldBe((int)HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task User_With_Questions_Create_Only_Can_Open_Create_Page_But_Not_Edit_Or_Import()
    {
        var identity = TestAuthIdentity.WithPermissions(
            "e2e-question-creator",
            ExamPermissions.Questions.Default,
            ExamPermissions.Questions.Create);

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync(identity);
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/questions/edit");
            await page.WaitForHeadingAsync("New Question");

            var editPageResponse = await page.GotoDomLoadedAsync($"/question-management/questions/edit/{_fixture.TestData.Question11Id}");
            editPageResponse.ShouldNotBeNull();
            editPageResponse.Ok.ShouldBeFalse();
            page.Url.ShouldContain("/Account/AccessDenied");

            var importPageResponse = await page.GotoDomLoadedAsync("/question-management/questions/import");
            importPageResponse.ShouldNotBeNull();
            importPageResponse.Ok.ShouldBeFalse();
            page.Url.ShouldContain("/Account/AccessDenied");
        }
    }

    [Fact]
    public async Task User_With_Questions_Update_Only_Can_Open_Edit_Page_But_Not_Create_Or_Import()
    {
        var identity = TestAuthIdentity.WithPermissions(
            "e2e-question-editor",
            ExamPermissions.Questions.Default,
            ExamPermissions.Questions.Update);

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync(identity);
        await using (context)
        {
            await page.GotoDomLoadedAsync($"/question-management/questions/edit/{_fixture.TestData.Question11Id}");
            await page.WaitForHeadingAsync("Edit");

            var createPageResponse = await page.GotoDomLoadedAsync("/question-management/questions/edit");
            createPageResponse.ShouldNotBeNull();
            createPageResponse.Ok.ShouldBeFalse();
            page.Url.ShouldContain("/Account/AccessDenied");

            var importPageResponse = await page.GotoDomLoadedAsync("/question-management/questions/import");
            importPageResponse.ShouldNotBeNull();
            importPageResponse.Ok.ShouldBeFalse();
            page.Url.ShouldContain("/Account/AccessDenied");
        }
    }

    [Fact]
    public async Task User_With_Questions_Import_Only_Can_Open_Import_Page_But_Not_Create_Or_Edit()
    {
        var identity = TestAuthIdentity.WithPermissions(
            "e2e-question-importer",
            ExamPermissions.Questions.Default,
            ExamPermissions.Questions.Import);

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync(identity);
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/questions/import");
            await page.WaitForHeadingAsync("Import");

            var createPageResponse = await page.GotoDomLoadedAsync("/question-management/questions/edit");
            createPageResponse.ShouldNotBeNull();
            createPageResponse.Ok.ShouldBeFalse();
            page.Url.ShouldContain("/Account/AccessDenied");

            var editPageResponse = await page.GotoDomLoadedAsync($"/question-management/questions/edit/{_fixture.TestData.Question11Id}");
            editPageResponse.ShouldNotBeNull();
            editPageResponse.Ok.ShouldBeFalse();
            page.Url.ShouldContain("/Account/AccessDenied");
        }
    }
}
