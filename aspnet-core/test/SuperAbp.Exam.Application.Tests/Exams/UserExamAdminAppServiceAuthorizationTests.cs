using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using SuperAbp.Exam.Admin.ExamManagement.UserExams;
using SuperAbp.Exam.Permissions;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Modularity;
using Xunit;

namespace SuperAbp.Exam.Exams;

public abstract class UserExamAdminAppServiceAuthorizationTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly IUserExamAdminAppService _userExamAdminAppService;
    private readonly MutablePermissionChecker _permissionChecker;

    protected UserExamAdminAppServiceAuthorizationTests()
    {
        _userExamAdminAppService = GetRequiredService<IUserExamAdminAppService>();
        _permissionChecker = GetRequiredService<MutablePermissionChecker>();
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        base.AfterAddApplication(services);

        services.AddSingleton<MutablePermissionChecker>();
        services.Replace(ServiceDescriptor.Transient<IAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IAbpAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IMethodInvocationAuthorizationService, MethodInvocationAuthorizationService>());
        services.Replace(ServiceDescriptor.Singleton<IPermissionChecker>(sp => sp.GetRequiredService<MutablePermissionChecker>()));
    }

    [Fact]
    public async Task Should_Reject_Unauthorized_GetListAsync()
    {
        _permissionChecker.SetGrantedPermissions();

        await Should.ThrowAsync<AbpAuthorizationException>(async () =>
            await _userExamAdminAppService.GetListAsync(new GetUserExamsInput
            {
                ExamId = Guid.NewGuid(),
                UserId = Guid.NewGuid()
            }));
    }

    [Fact]
    public async Task Should_Reject_Unauthorized_GetAsync()
    {
        _permissionChecker.SetGrantedPermissions();

        await Should.ThrowAsync<AbpAuthorizationException>(async () =>
            await _userExamAdminAppService.GetAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Should_Reject_Unauthorized_ReviewQuestionsAsync()
    {
        _permissionChecker.SetGrantedPermissions();

        await Should.ThrowAsync<AbpAuthorizationException>(async () =>
            await _userExamAdminAppService.ReviewQuestionsAsync(Guid.NewGuid(), []));
    }

    [Fact]
    public async Task Should_Allow_GetListAsync_With_Exams_Default_Permission()
    {
        _permissionChecker.SetGrantedPermissions(ExamPermissions.Exams.Default);

        var result = await _userExamAdminAppService.GetListAsync(new GetUserExamsInput
        {
            ExamId = Guid.NewGuid(),
            UserId = Guid.NewGuid()
        });
        result.ShouldNotBeNull();
    }
}
