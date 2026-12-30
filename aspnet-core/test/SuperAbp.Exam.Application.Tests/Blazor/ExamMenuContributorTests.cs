using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor.Client.Navigation;
using SuperAbp.Exam.Permissions;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.SimpleStateChecking;
using Volo.Abp.UI.Navigation;
using Volo.Abp.Users;
using Xunit;

namespace SuperAbp.Exam.Blazor;

public class ExamMenuContributorTests
{
    private const string AuthServerAuthority = "https://localhost:44386";
    private const string ExpectedManageUrl = "https://localhost:44386/Account/Manage";

    [Fact]
    public async Task ConfigureUserMenu_Should_Add_AuthServer_AccountManage_Item_For_Authenticated_Users()
    {
        var contributor = CreateContributor();
        var menu = new ApplicationMenu(StandardMenus.User);

        await using var provider = BuildServiceProvider(isAuthenticated: true);
        var context = new MenuConfigurationContext(menu, provider);

        await contributor.ConfigureMenuAsync(context);

        var manageItem = menu.Items.SingleOrDefault(x => x.Name == "Account.Manage");
        manageItem.ShouldNotBeNull();
        manageItem.Url.ShouldBe(ExpectedManageUrl);
        manageItem.Target.ShouldBe("_blank");
        manageItem.Icon.ShouldBe("fa fa-cog");
        manageItem.Order.ShouldBe(900);

        (await EvaluateStateCheckersAsync(manageItem, isAuthenticated: true)).ShouldBeTrue();
        (await EvaluateStateCheckersAsync(manageItem, isAuthenticated: false)).ShouldBeFalse();
    }

    [Fact]
    public async Task ConfigureMainMenu_SystemNotifications_Should_Require_Authentication_Without_Notification_Permission()
    {
        var contributor = CreateContributor();
        var menu = new ApplicationMenu(StandardMenus.Main);
        menu.AddItem(new ApplicationMenuItem(DefaultMenuNames.Application.Main.Administration, "Administration"));

        await using var provider = BuildServiceProvider(isAuthenticated: true);
        var context = new MenuConfigurationContext(menu, provider);

        await contributor.ConfigureMenuAsync(context);

        var systemMenu = menu.Items.SingleOrDefault(x => x.Name == ExamMenus.System);
        systemMenu.ShouldNotBeNull();

        var notificationsItem = systemMenu.Items.SingleOrDefault(x => x.Name == ExamMenus.SystemNotifications);
        notificationsItem.ShouldNotBeNull();
        notificationsItem.Url.ShouldBe("/sys/notifications");

        // Authenticated user without Exam.Notifications permission must still see personal notifications menu item.
        (await EvaluateStateCheckersAsync(
            notificationsItem,
            isAuthenticated: true,
            grantedPermissions: [ExamPermissions.QuestionBanks.Default])).ShouldBeTrue();

        // Unauthenticated user must not see personal notifications menu item.
        (await EvaluateStateCheckersAsync(
            notificationsItem,
            isAuthenticated: false,
            grantedPermissions: [ExamPermissions.Notifications.Default])).ShouldBeFalse();
    }

    [Fact]
    public async Task ConfigureMainMenu_KnowledgePoints_Should_Be_Under_QuestionManagement_With_KnowledgePoints_Permission()
    {
        var contributor = CreateContributor();
        var menu = new ApplicationMenu(StandardMenus.Main);
        menu.AddItem(new ApplicationMenuItem(DefaultMenuNames.Application.Main.Administration, "Administration"));

        await using var provider = BuildServiceProvider(isAuthenticated: true);
        var context = new MenuConfigurationContext(menu, provider);

        await contributor.ConfigureMenuAsync(context);

        var questionManagementMenu = menu.Items.SingleOrDefault(x => x.Name == ExamMenus.QuestionManagement);
        questionManagementMenu.ShouldNotBeNull();

        var knowledgePointsItem = questionManagementMenu.Items.SingleOrDefault(x => x.Url == "/question-management/knowledge-points");
        knowledgePointsItem.ShouldNotBeNull();

        var systemMenu = menu.Items.SingleOrDefault(x => x.Name == ExamMenus.System);
        systemMenu.ShouldNotBeNull();
        systemMenu.Items.ShouldNotContain(x => x.Url == "/sys/knowledge-points");

        (await EvaluateStateCheckersAsync(
            knowledgePointsItem,
            isAuthenticated: true,
            grantedPermissions: [ExamPermissions.KnowledgePoints.Default])).ShouldBeTrue();

        (await EvaluateStateCheckersAsync(
            knowledgePointsItem,
            isAuthenticated: true,
            grantedPermissions: [ExamPermissions.QuestionBanks.Default])).ShouldBeFalse();
    }

    private static ExamMenuContributor CreateContributor()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
            [
                new KeyValuePair<string, string?>("AuthServer:Authority", AuthServerAuthority)
            ])
            .Build();

        return new ExamMenuContributor(configuration);
    }

    private static async Task<bool> EvaluateStateCheckersAsync(
        ApplicationMenuItem item,
        bool isAuthenticated,
        params string[] grantedPermissions)
    {
        await using var provider = BuildServiceProvider(isAuthenticated, grantedPermissions);
        var checkerContext = new SimpleStateCheckerContext<ApplicationMenuItem>(provider, item);

        foreach (var checker in item.StateCheckers)
        {
            if (!await checker.IsEnabledAsync(checkerContext))
            {
                return false;
            }
        }

        return true;
    }

    private static ServiceProvider BuildServiceProvider(
        bool isAuthenticated,
        params string[] grantedPermissions)
    {
        var services = new ServiceCollection();
        services.AddTransient<IAbpLazyServiceProvider, AbpLazyServiceProvider>();
        services.AddSingleton<IStringLocalizerFactory, PassthroughStringLocalizerFactory>();
        services.AddSingleton<ICurrentUser>(new FakeCurrentUser(isAuthenticated));
        services.AddSingleton<IPermissionChecker>(new FakePermissionChecker(grantedPermissions));
        return services.BuildServiceProvider();
    }

    private sealed class PassthroughStringLocalizerFactory : IStringLocalizerFactory
    {
        public IStringLocalizer Create(Type resourceSource) => new PassthroughStringLocalizer();

        public IStringLocalizer Create(string baseName, string location) => new PassthroughStringLocalizer();
    }

    private sealed class PassthroughStringLocalizer : IStringLocalizer
    {
        public LocalizedString this[string name] => new(name, name);

        public LocalizedString this[string name, params object[] arguments] =>
            new(name, string.Format(CultureInfo.InvariantCulture, name, arguments));

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }

    private sealed class FakeCurrentUser(bool isAuthenticated) : ICurrentUser
    {
        public bool IsAuthenticated => isAuthenticated;
        public Guid? Id => isAuthenticated ? Guid.Parse("11111111-1111-1111-1111-111111111111") : null;
        public string? UserName => isAuthenticated ? "test-user" : null;
        public string? Name => UserName;
        public string? SurName => null;
        public string? PhoneNumber => null;
        public bool PhoneNumberVerified => false;
        public string? Email => isAuthenticated ? "test-user@example.com" : null;
        public bool EmailVerified => false;
        public Guid? TenantId => null;
        public string[] Roles => [];
        public Claim? FindClaim(string claimType) => null;
        public Claim[] FindClaims(string claimType) => [];
        public Claim[] GetAllClaims() => [];
        public bool IsInRole(string roleName) => false;
    }

    private sealed class FakePermissionChecker(IEnumerable<string> grantedPermissions) : IPermissionChecker
    {
        private readonly HashSet<string> _granted = new(grantedPermissions, StringComparer.Ordinal);

        public Task<bool> IsGrantedAsync(string name) => Task.FromResult(_granted.Contains(name));

        public Task<bool> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string name) =>
            Task.FromResult(_granted.Contains(name));

        public Task<MultiplePermissionGrantResult> IsGrantedAsync(string[] names)
        {
            var result = new MultiplePermissionGrantResult();
            foreach (var name in names)
            {
                result.Result[name] = _granted.Contains(name)
                    ? PermissionGrantResult.Granted
                    : PermissionGrantResult.Prohibited;
            }

            return Task.FromResult(result);
        }

        public Task<MultiplePermissionGrantResult> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string[] names) =>
            IsGrantedAsync(names);
    }
}
