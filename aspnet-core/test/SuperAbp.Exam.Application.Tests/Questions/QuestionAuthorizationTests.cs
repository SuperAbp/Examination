using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using SuperAbp.Exam.Admin.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.Admin.QuestionManagement.Questions;
using SuperAbp.Exam.Permissions;
using SuperAbp.Exam.QuestionManagement.Questions;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Xunit;
using GetQuestionsInput = SuperAbp.Exam.Admin.QuestionManagement.Questions.GetQuestionsInput;

namespace SuperAbp.Exam.Questions;

public abstract class QuestionAuthorizationTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly MutablePermissionChecker _permissionChecker = new();
    private readonly ExamTestData _testData;
    private readonly IQuestionAdminAppService _questionAppService;
    private readonly IQuestionBankAdminAppService _questionBankAppService;
    private readonly ICurrentPrincipalAccessor _currentPrincipalAccessor;

    protected QuestionAuthorizationTests()
    {
        _testData = GetRequiredService<ExamTestData>();
        _questionAppService = GetRequiredService<IQuestionAdminAppService>();
        _questionBankAppService = GetRequiredService<IQuestionBankAdminAppService>();
        _currentPrincipalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Transient<IAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IAbpAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IMethodInvocationAuthorizationService, MethodInvocationAuthorizationService>());
        services.Replace(ServiceDescriptor.Singleton<IPermissionChecker>(_permissionChecker));
    }

    private IDisposable UseAuthenticatedUser(params string[] grantedPermissions)
    {
        _permissionChecker.SetGrantedPermissions(grantedPermissions);
        var identity = new ClaimsIdentity(
        [
            new Claim(AbpClaimTypes.UserId, Guid.NewGuid().ToString()),
            new Claim(AbpClaimTypes.UserName, "auth-test-user")
        ], "TestAuth");
        return _currentPrincipalAccessor.Change(new ClaimsPrincipal(identity));
    }

    [Fact]
    public async Task QuestionAdmin_Should_Deny_Read_Without_Default_Permission()
    {
        using (UseAuthenticatedUser())
        {
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _questionAppService.GetListAsync(new GetQuestionsInput()));
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _questionAppService.GetEditorAsync(_testData.Question11Id));
        }
    }

    [Fact]
    public async Task QuestionAdmin_With_Only_Default_Should_Allow_Read_And_Deny_Write_And_Import()
    {
        using (UseAuthenticatedUser(ExamPermissions.Questions.Default))
        {
            var list = await _questionAppService.GetListAsync(new GetQuestionsInput());
            list.Items.Count.ShouldBeGreaterThan(0);

            var editor = await _questionAppService.GetEditorAsync(_testData.Question11Id);
            editor.ShouldNotBeNull();

            await Should.ThrowAsync<AbpAuthorizationException>(() => _questionAppService.CreateAsync(new QuestionCreateDto
            {
                QuestionBankId = _testData.QuestionBank1Id,
                QuestionType = QuestionType.SingleSelect.Value,
                Content = "Unauthorized_Create_Content",
                Options =
                [
                    new QuestionCreateOrUpdateAnswerDto { Content = "A", Right = true },
                    new QuestionCreateOrUpdateAnswerDto { Content = "B", Right = false }
                ]
            }));

            await Should.ThrowAsync<AbpAuthorizationException>(() => _questionAppService.UpdateAsync(_testData.Question11Id, new QuestionUpdateDto
            {
                QuestionBankId = _testData.QuestionBank1Id,
                Content = "Unauthorized_Update_Content",
                Options =
                [
                    new QuestionCreateOrUpdateAnswerDto { Content = "A", Right = true },
                    new QuestionCreateOrUpdateAnswerDto { Content = "B", Right = false }
                ]
            }));

            await Should.ThrowAsync<AbpAuthorizationException>(() => _questionAppService.ImportAsync(new QuestionImportDto
            {
                QuestionBankId = _testData.QuestionBank1Id,
                QuestionType = QuestionType.SingleSelect.Value,
                Content = "1. Unauthorized import\nA. Opt1\nB. Opt2\n答案：A"
            }));

            await Should.ThrowAsync<AbpAuthorizationException>(() => _questionAppService.DeleteAsync(_testData.Question11Id));
            await Should.ThrowAsync<AbpAuthorizationException>(() => _questionAppService.DeleteAnswerAsync(_testData.Question11Id, Guid.NewGuid()));
        }
    }

    [Fact]
    public async Task QuestionAdmin_With_Granular_Permissions_Should_Allow_Matching_Operations()
    {
        Guid createdId;
        using (UseAuthenticatedUser(ExamPermissions.Questions.Default, ExamPermissions.Questions.Create))
        {
            var created = await _questionAppService.CreateAsync(new QuestionCreateDto
            {
                QuestionBankId = _testData.QuestionBank1Id,
                QuestionType = QuestionType.SingleSelect.Value,
                Content = "Authorized_Create_Content",
                Options =
                [
                    new QuestionCreateOrUpdateAnswerDto { Content = "A", Right = true },
                    new QuestionCreateOrUpdateAnswerDto { Content = "B", Right = false }
                ]
            });
            createdId = created.Id;
        }

        using (UseAuthenticatedUser(ExamPermissions.Questions.Default, ExamPermissions.Questions.Update))
        {
            var updated = await _questionAppService.UpdateAsync(createdId, new QuestionUpdateDto
            {
                QuestionBankId = _testData.QuestionBank1Id,
                Content = "Authorized_Update_Content",
                Options =
                [
                    new QuestionCreateOrUpdateAnswerDto { Content = "A1", Right = true },
                    new QuestionCreateOrUpdateAnswerDto { Content = "B1", Right = false }
                ]
            });
            updated.Content.ShouldBe("Authorized_Update_Content");
        }

        using (UseAuthenticatedUser(ExamPermissions.Questions.Default, ExamPermissions.Questions.Import))
        {
            await _questionAppService.ImportAsync(new QuestionImportDto
            {
                QuestionBankId = _testData.QuestionBank1Id,
                QuestionType = QuestionType.SingleSelect.Value,
                Content = "1. Authorized import question\nA. Opt1\nB. Opt2\n答案：A"
            });
        }

        using (UseAuthenticatedUser(ExamPermissions.Questions.Default, ExamPermissions.Questions.Delete))
        {
            await _questionAppService.DeleteAsync(createdId);
        }
    }

    [Fact]
    public async Task QuestionBankAdmin_Should_Deny_Read_Without_Default_Permission()
    {
        using (UseAuthenticatedUser())
        {
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _questionBankAppService.GetListAsync(new GetQuestionBanksInput()));
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _questionBankAppService.GetAsync(_testData.QuestionBank1Id));
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _questionBankAppService.GetEditorAsync(_testData.QuestionBank1Id));
        }
    }

    [Fact]
    public async Task QuestionBankAdmin_With_Only_Default_Should_Allow_Read_And_Deny_Write()
    {
        using (UseAuthenticatedUser(ExamPermissions.QuestionBanks.Default))
        {
            var list = await _questionBankAppService.GetListAsync(new GetQuestionBanksInput());
            list.Items.Count.ShouldBeGreaterThan(0);

            var detail = await _questionBankAppService.GetAsync(_testData.QuestionBank1Id);
            detail.ShouldNotBeNull();

            await Should.ThrowAsync<AbpAuthorizationException>(() => _questionBankAppService.CreateAsync(new QuestionBankCreateDto
            {
                Title = "Unauthorized_Bank_Create"
            }));

            await Should.ThrowAsync<AbpAuthorizationException>(() => _questionBankAppService.UpdateAsync(_testData.QuestionBank1Id, new QuestionBankUpdateDto
            {
                Title = "Unauthorized_Bank_Update"
            }));

            await Should.ThrowAsync<AbpAuthorizationException>(() => _questionBankAppService.DeleteAsync(_testData.QuestionBank1Id));
        }
    }

    [Fact]
    public async Task QuestionBankAdmin_With_Granular_Permissions_Should_Allow_Matching_Operations()
    {
        Guid createdId;
        using (UseAuthenticatedUser(ExamPermissions.QuestionBanks.Default, ExamPermissions.QuestionBanks.Create))
        {
            var created = await _questionBankAppService.CreateAsync(new QuestionBankCreateDto
            {
                Title = "Authorized_Bank_Create",
                Remark = "Remark"
            });
            createdId = created.Id;
        }

        using (UseAuthenticatedUser(ExamPermissions.QuestionBanks.Default, ExamPermissions.QuestionBanks.Update))
        {
            var updated = await _questionBankAppService.UpdateAsync(createdId, new QuestionBankUpdateDto
            {
                Title = "Authorized_Bank_Update",
                Remark = "Updated"
            });
            updated.Title.ShouldBe("Authorized_Bank_Update");
        }

        using (UseAuthenticatedUser(ExamPermissions.QuestionBanks.Default, ExamPermissions.QuestionBanks.Delete))
        {
            await _questionBankAppService.DeleteAsync(createdId);
        }
    }
}
