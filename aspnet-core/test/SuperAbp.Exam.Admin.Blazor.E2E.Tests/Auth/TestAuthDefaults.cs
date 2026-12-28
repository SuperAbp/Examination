using Microsoft.AspNetCore.Authentication.Cookies;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Auth;

public static class TestAuthDefaults
{
    public const string AuthenticationScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    public const string SignInPath = "/__test/auth/sign-in";
    public const string SessionIdQueryParameter = "sessionId";

    public static string BuildSignInUrl(string sessionId)
    {
        return $"{SignInPath}?{SessionIdQueryParameter}={sessionId}";
    }
}
