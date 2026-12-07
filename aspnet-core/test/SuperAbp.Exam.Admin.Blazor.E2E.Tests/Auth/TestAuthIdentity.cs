using System;
using System.Collections.Generic;
using System.Linq;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Auth;

public sealed record TestAuthIdentity(
    Guid UserId,
    string UserName,
    string Email,
    IReadOnlyCollection<string> Roles,
    IReadOnlySet<string>? AllowedPermissions)
{
    public static TestAuthIdentity Admin(Guid userId, string userName = "admin", string email = "admin@abp.io")
    {
        return new TestAuthIdentity(
            UserId: userId,
            UserName: userName,
            Email: email,
            Roles: ["admin"],
            AllowedPermissions: null);
    }

    public static TestAuthIdentity WithPermissions(
        string userName,
        params string[] permissions)
    {
        return new TestAuthIdentity(
            UserId: Guid.NewGuid(),
            UserName: userName,
            Email: $"{userName}@e2e.local",
            Roles: ["e2e-custom"],
            AllowedPermissions: permissions.ToHashSet(StringComparer.Ordinal));
    }
}
