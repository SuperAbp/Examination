using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor.E2E.Auth;
using SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;
using SuperAbp.Exam.Permissions;
using Xunit;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Tests;

[Collection(ExamAdminBlazorE2ECollection.Name)]
public class AdminUserExamAuthorizationTests
{
    private readonly ExamAdminBlazorE2EFixture _fixture;

    public AdminUserExamAuthorizationTests(ExamAdminBlazorE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task User_Without_Exams_Default_Permission_Receives_403_From_UserExam_Api_And_AccessDenied_On_Detail_Page()
    {
        var identity = TestAuthIdentity.WithPermissions(
            "e2e-userexam-unauthorized",
            ExamPermissions.QuestionBanks.Default);

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync(identity);
        await using (context)
        {
            await page.GotoDomLoadedAsync("/");
            var xsrfToken = await GetXsrfTokenAsync(context);

            var examId = Guid.NewGuid();
            var userId = Guid.NewGuid();
            var userExamId = Guid.NewGuid();

            var ajaxHeaders = new Dictionary<string, string>
            {
                ["X-Requested-With"] = "XMLHttpRequest"
            };

            var listResponse = await context.APIRequest.GetAsync(
                $"/api/user-exam?examId={examId}&userId={userId}",
                new APIRequestContextOptions { Headers = ajaxHeaders });
            listResponse.Status.ShouldBe((int)HttpStatusCode.Forbidden);

            var detailResponse = await context.APIRequest.GetAsync(
                $"/api/user-exam/{userExamId}",
                new APIRequestContextOptions { Headers = ajaxHeaders });
            detailResponse.Status.ShouldBe((int)HttpStatusCode.Forbidden);

            var patchHeaders = new Dictionary<string, string>(ajaxHeaders);
            if (!string.IsNullOrWhiteSpace(xsrfToken))
            {
                patchHeaders["RequestVerificationToken"] = xsrfToken;
            }

            var reviewResponse = await context.APIRequest.PatchAsync(
                $"/api/user-exam/review?id={userExamId}",
                new APIRequestContextOptions
                {
                    Headers = patchHeaders,
                    DataObject = Array.Empty<object>()
                });
            reviewResponse.Status.ShouldBe((int)HttpStatusCode.Forbidden);

            var pageResponse = await page.GotoDomLoadedAsync($"/exam-management/user-exams/{userExamId}");
            pageResponse.ShouldNotBeNull();
            pageResponse.Ok.ShouldBeFalse();
            page.Url.ShouldContain("/Account/AccessDenied");
        }
    }

    [Fact]
    public async Task User_With_Exams_Default_Permission_Can_Call_UserExam_List_Api()
    {
        var identity = TestAuthIdentity.WithPermissions(
            "e2e-userexam-authorized",
            ExamPermissions.Exams.Default);

        var (context, _) = await _fixture.CreateAuthenticatedPageAsync(identity);
        await using (context)
        {
            var listResponse = await context.APIRequest.GetAsync(
                $"/api/user-exam?examId={Guid.NewGuid()}&userId={Guid.NewGuid()}",
                new APIRequestContextOptions
                {
                    Headers = new Dictionary<string, string>
                    {
                        ["X-Requested-With"] = "XMLHttpRequest"
                    }
                });
            listResponse.Status.ShouldBe((int)HttpStatusCode.OK);
        }
    }

    private static async Task<string?> GetXsrfTokenAsync(IBrowserContext context)
    {
        var cookies = await context.CookiesAsync();
        return cookies.FirstOrDefault(c => c.Name == "XSRF-TOKEN")?.Value;
    }
}
