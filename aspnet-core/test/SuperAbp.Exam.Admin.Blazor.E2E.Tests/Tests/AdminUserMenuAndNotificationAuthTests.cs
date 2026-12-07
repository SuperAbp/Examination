using System.Collections.Generic;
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
public class AdminUserMenuAndNotificationAuthTests
{
    private static readonly APIRequestContextOptions AjaxRequestOptions = new()
    {
        Headers = new Dictionary<string, string>
        {
            ["X-Requested-With"] = "XMLHttpRequest"
        }
    };

    private readonly ExamAdminBlazorE2EFixture _fixture;

    public AdminUserMenuAndNotificationAuthTests(ExamAdminBlazorE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Authenticated_Admin_Without_Notification_Permission_Can_Access_Personal_Notifications_Page_And_Apis()
    {
        var identity = TestAuthIdentity.WithPermissions(
            "no-notif-admin",
            ExamPermissions.QuestionBanks.Default);

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync(identity);
        await using (context)
        {
            await page.GotoDomLoadedAsync("/");
            await page.WaitForVisibleTextAsync("System");
            (await page.Locator("a[href='/sys/notifications']").CountAsync()).ShouldBeGreaterThan(0);

            var response = await page.GotoDomLoadedAsync("/sys/notifications");
            response.ShouldNotBeNull();
            response.Ok.ShouldBeTrue();
            page.Url.ShouldNotContain("/Account/AccessDenied");

            await page.WaitForHeadingAsync("Notifications");
            await page.WaitForButtonAsync("Search");

            var unreadCountResponse = await context.APIRequest.GetAsync(
                "/api/app/notification-admin/unread-count",
                AjaxRequestOptions);
            unreadCountResponse.Status.ShouldBe((int)HttpStatusCode.OK);

            var myListResponse = await context.APIRequest.GetAsync(
                "/api/app/notification-admin/my-list",
                AjaxRequestOptions);
            myListResponse.Status.ShouldBe((int)HttpStatusCode.OK);

            // Management-level list endpoint must still require Exam.Notifications.Management.
            var managementListResponse = await context.APIRequest.GetAsync(
                "/api/app/notification-admin",
                AjaxRequestOptions);
            managementListResponse.Status.ShouldBe((int)HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task Unauthenticated_User_Cannot_Access_Personal_Notifications_Page_Or_Api()
    {
        var (context, page) = await _fixture.CreateAnonymousPageAsync();
        await using (context)
        {
            var response = await page.GotoDomLoadedAsync("/sys/notifications");
            response.ShouldNotBeNull();
            response.Ok.ShouldBeFalse();
            (await page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Notifications" }).CountAsync()).ShouldBe(0);

            var unreadCountResponse = await context.APIRequest.GetAsync(
                "/api/app/notification-admin/unread-count",
                AjaxRequestOptions);
            unreadCountResponse.Status.ShouldBe((int)HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task Authenticated_User_Can_See_AuthServer_AccountManage_Link_In_User_Menu()
    {
        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/");
            await page.WaitForVisibleTextAsync("Home");

            var manageAccountLink = page.Locator("a#MenuItem_Account_Manage[target='_blank']").First;
            await manageAccountLink.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Attached
            });

            var href = await manageAccountLink.GetAttributeAsync("href");
            href.ShouldNotBeNullOrWhiteSpace();
            href.ShouldEndWith("/Account/Manage");
        }

        var (anonContext, anonPage) = await _fixture.CreateAnonymousPageAsync();
        await using (anonContext)
        {
            await anonPage.GotoDomLoadedAsync("/");
            (await anonPage.Locator("a#MenuItem_Account_Manage").CountAsync()).ShouldBe(0);
        }
    }
}
