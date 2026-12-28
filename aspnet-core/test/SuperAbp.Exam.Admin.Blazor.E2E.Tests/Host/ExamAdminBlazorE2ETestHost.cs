using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SuperAbp.Exam.Admin.Blazor.E2E.Auth;
using Volo.Abp.Data;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Host;

public sealed class ExamAdminBlazorE2ETestHost : IAsyncDisposable
{
    private WebApplication? _app;
    private TestAuthSessionStore? _sessionStore;

    public string BaseUrl { get; private set; } = string.Empty;
    public TestAuthIdentity DefaultAdminIdentity { get; private set; } = default!;
    public ExamTestData TestData { get; private set; } = default!;
    public IServiceProvider Services => _app?.Services ?? throw new InvalidOperationException("Test host has not been started.");

    public async Task StartAsync()
    {
        var contentRootPath = ResolveAdminBlazorContentRoot();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(ExamAdminBlazorModule).Assembly.GetName().Name,
            ContentRootPath = contentRootPath,
            EnvironmentName = Environments.Development
        });

        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["App:SelfUrl"] = "http://127.0.0.1",
            ["App:DisablePII"] = "false",
            ["AuthServer:Authority"] = "http://127.0.0.1",
            ["AuthServer:RequireHttpsMetadata"] = "false",
            ["AuthServer:ClientId"] = "Exam_BlazorServerTiered",
            ["AuthServer:ClientSecret"] = "1q2w3e*",
            ["EventBus:Rebus:UseInMemory"] = "true",
            ["StringEncryption:DefaultPassPhrase"] = "0bKneRdbf455j92s"
        });

        builder.WebHost.UseStaticWebAssets();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Host.UseAutofac();

        await builder.AddApplicationAsync<ExamAdminBlazorE2ETestModule>();

        var app = builder.Build();
        _app = app;
        _sessionStore = app.Services.GetRequiredService<TestAuthSessionStore>();
        TestData = app.Services.GetRequiredService<ExamTestData>();

        RegisterTestMiddlewares(app, _sessionStore);

        await app.InitializeApplicationAsync();
        await SeedDatabaseAndResolveAdminAsync(app.Services);
        await app.StartAsync();

        var addresses = app.Services
            .GetRequiredService<IServer>()
            .Features
            .Get<IServerAddressesFeature>()
            ?.Addresses;

        BaseUrl = addresses?.FirstOrDefault()?.TrimEnd('/')
            ?? throw new InvalidOperationException("Failed to resolve the dynamic Kestrel base URL for E2E test host.");
    }

    public string RegisterSession(TestAuthIdentity identity)
    {
        if (_sessionStore == null)
        {
            throw new InvalidOperationException("Test host has not been started.");
        }

        return _sessionStore.Register(identity);
    }

    private static void RegisterTestMiddlewares(WebApplication app, TestAuthSessionStore sessionStore)
    {
        // Intercept /appsettings.json and /appsettings.Development.json so Blazor WebAssembly proxies target this dynamic test host origin.
        app.Use(async (httpContext, next) =>
        {
            if (HttpMethods.IsGet(httpContext.Request.Method) &&
                (httpContext.Request.Path.Equals("/appsettings.json", StringComparison.OrdinalIgnoreCase) ||
                 httpContext.Request.Path.Equals("/appsettings.Development.json", StringComparison.OrdinalIgnoreCase)))
            {
                var origin = $"{httpContext.Request.Scheme}://{httpContext.Request.Host}";
                httpContext.Response.ContentType = "application/json; charset=utf-8";
                await httpContext.Response.WriteAsJsonAsync(new
                {
                    AuthServer = new { Authority = origin },
                    RemoteServices = new { Default = new { BaseUrl = origin } }
                });
                return;
            }

            if (HttpMethods.IsGet(httpContext.Request.Method) &&
                httpContext.Request.Path.Equals(TestAuthDefaults.SignInPath, StringComparison.OrdinalIgnoreCase))
            {
                var sessionId = httpContext.Request.Query[TestAuthDefaults.SessionIdQueryParameter].ToString();
                if (string.IsNullOrWhiteSpace(sessionId) || !sessionStore.TryGet(sessionId, out var identity) || identity == null)
                {
                    httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
                    await httpContext.Response.WriteAsync("Invalid or unknown test auth sessionId.");
                    return;
                }

                var claims = new List<Claim>
                {
                    new(AbpClaimTypes.UserId, identity.UserId.ToString()),
                    new(AbpClaimTypes.UserName, identity.UserName),
                    new(AbpClaimTypes.Email, identity.Email),
                    new(ClaimTypes.NameIdentifier, identity.UserId.ToString()),
                    new(ClaimTypes.Name, identity.UserName),
                    new(ExamE2EClaimTypes.SessionId, sessionId)
                };

                foreach (var role in identity.Roles)
                {
                    claims.Add(new Claim(AbpClaimTypes.Role, role));
                    claims.Add(new Claim(ClaimTypes.Role, role));
                }

                var principal = new ClaimsPrincipal(
                    new ClaimsIdentity(claims, authenticationType: TestAuthDefaults.AuthenticationScheme, nameType: AbpClaimTypes.UserName, roleType: AbpClaimTypes.Role));

                await httpContext.SignInAsync(TestAuthDefaults.AuthenticationScheme, principal, new AuthenticationProperties
                {
                    IsPersistent = true,
                    ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1)
                });

                httpContext.Response.StatusCode = StatusCodes.Status200OK;
                httpContext.Response.ContentType = "text/plain; charset=utf-8";
                await httpContext.Response.WriteAsync("OK");
                return;
            }

            await next();
        });
    }

    private async Task SeedDatabaseAndResolveAdminAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var dataSeeder = scope.ServiceProvider.GetRequiredService<IDataSeeder>();
        await dataSeeder.SeedAsync();

        var userRepository = scope.ServiceProvider.GetRequiredService<IIdentityUserRepository>();
        var adminUser = await userRepository.FindByNormalizedUserNameAsync(
            IdentityDataSeedContributor.AdminUserNameDefaultValue.ToUpperInvariant());

        if (adminUser == null)
        {
            throw new InvalidOperationException("Default admin user was not seeded into the SQLite E2E database.");
        }

        DefaultAdminIdentity = TestAuthIdentity.Admin(
            adminUser.Id,
            adminUser.UserName,
            adminUser.Email);
    }

    private static string ResolveAdminBlazorContentRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current != null)
        {
            var candidate = Path.Combine(current.FullName, "src", "SuperAbp.Exam.Admin.Blazor");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException(
            $"Could not locate 'src/SuperAbp.Exam.Admin.Blazor' starting from '{AppContext.BaseDirectory}'.");
    }

    public async ValueTask DisposeAsync()
    {
        if (_app != null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
            _app = null;
        }
    }
}
