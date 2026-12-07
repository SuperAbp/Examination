using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Volo.Abp.Authorization.Permissions;

namespace SuperAbp.Exam;

public sealed class MutablePermissionChecker : IPermissionChecker
{
    private HashSet<string> _grantedPermissions = new(StringComparer.Ordinal);

    public void SetGrantedPermissions(params string[] permissions)
    {
        _grantedPermissions = new HashSet<string>(permissions, StringComparer.Ordinal);
    }

    public void SetGrantedPermissions(IEnumerable<string> permissions)
    {
        _grantedPermissions = new HashSet<string>(permissions, StringComparer.Ordinal);
    }

    public Task<bool> IsGrantedAsync(string name)
    {
        return Task.FromResult(_grantedPermissions.Contains(name));
    }

    public Task<bool> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string name)
    {
        return Task.FromResult(_grantedPermissions.Contains(name));
    }

    public Task<MultiplePermissionGrantResult> IsGrantedAsync(string[] names)
    {
        var result = new MultiplePermissionGrantResult();
        foreach (var name in names)
        {
            result.Result[name] = _grantedPermissions.Contains(name)
                ? PermissionGrantResult.Granted
                : PermissionGrantResult.Prohibited;
        }

        return Task.FromResult(result);
    }

    public Task<MultiplePermissionGrantResult> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string[] names)
    {
        return IsGrantedAsync(names);
    }
}
