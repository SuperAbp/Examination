using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Security.Claims;
using Volo.Abp.SimpleStateChecking;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Auth;

public class TestPermissionChecker : PermissionChecker
{
    private readonly TestAuthSessionStore _sessionStore;

    public TestPermissionChecker(
        ICurrentPrincipalAccessor principalAccessor,
        IPermissionDefinitionManager permissionDefinitionManager,
        ICurrentTenant currentTenant,
        IPermissionValueProviderManager permissionValueProviderManager,
        ISimpleStateCheckerManager<PermissionDefinition> stateCheckerManager,
        TestAuthSessionStore sessionStore)
        : base(
            principalAccessor,
            permissionDefinitionManager,
            currentTenant,
            permissionValueProviderManager,
            stateCheckerManager)
    {
        _sessionStore = sessionStore;
    }

    public override async Task<bool> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string name)
    {
        if (TryGetExplicitPermissions(claimsPrincipal, out var allowedPermissions))
        {
            return allowedPermissions!.Contains(name);
        }

        return await base.IsGrantedAsync(claimsPrincipal, name);
    }

    public override async Task<MultiplePermissionGrantResult> IsGrantedAsync(
        ClaimsPrincipal? claimsPrincipal,
        string[] names)
    {
        if (TryGetExplicitPermissions(claimsPrincipal, out var allowedPermissions))
        {
            var result = new MultiplePermissionGrantResult();
            foreach (var name in names.Distinct(StringComparer.Ordinal))
            {
                result.Result[name] = allowedPermissions!.Contains(name)
                    ? PermissionGrantResult.Granted
                    : PermissionGrantResult.Prohibited;
            }

            return result;
        }

        return await base.IsGrantedAsync(claimsPrincipal, names);
    }

    private bool TryGetExplicitPermissions(
        ClaimsPrincipal? claimsPrincipal,
        out System.Collections.Generic.IReadOnlySet<string>? allowedPermissions)
    {
        allowedPermissions = null;
        var sessionId = claimsPrincipal?.FindFirst(ExamE2EClaimTypes.SessionId)?.Value;
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return false;
        }

        if (_sessionStore.TryGet(sessionId, out var identity) && identity?.AllowedPermissions != null)
        {
            allowedPermissions = identity.AllowedPermissions;
            return true;
        }

        return false;
    }
}
