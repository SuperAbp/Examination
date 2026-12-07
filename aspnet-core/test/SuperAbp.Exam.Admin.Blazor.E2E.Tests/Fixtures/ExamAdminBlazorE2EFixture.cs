using System;
using System.Threading.Tasks;
using Microsoft.Playwright;
using SuperAbp.Exam.Admin.Blazor.E2E.Auth;
using SuperAbp.Exam.Admin.Blazor.E2E.Host;
using Xunit;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;

[CollectionDefinition(Name)]
public sealed class ExamAdminBlazorE2ECollection : ICollectionFixture<ExamAdminBlazorE2EFixture>
{
    public const string Name = "ExamAdminBlazorE2E";
}

public sealed class ExamAdminBlazorE2EFixture : IAsyncLifetime
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public ExamAdminBlazorE2ETestHost Host { get; } = new();
    public string BaseUrl => Host.BaseUrl;
    public ExamTestData TestData => Host.TestData;
    public TestAuthIdentity DefaultAdminIdentity => Host.DefaultAdminIdentity;

    public async Task InitializeAsync()
    {
        await Host.StartAsync();

        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true
        });
    }

    public async Task<(IBrowserContext Context, IPage Page)> CreateAnonymousPageAsync()
    {
        if (_browser == null)
        {
            throw new InvalidOperationException("Playwright browser has not been initialized.");
        }

        var context = await _browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = BaseUrl,
            Locale = "en-US",
            ViewportSize = new ViewportSize { Width = 1440, Height = 900 }
        });

        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(20_000);

        return (context, page);
    }

    public async Task<(IBrowserContext Context, IPage Page)> CreateAuthenticatedPageAsync(TestAuthIdentity? identity = null)
    {
        var (context, page) = await CreateAnonymousPageAsync();

        var sessionId = Host.RegisterSession(identity ?? DefaultAdminIdentity);
        var response = await page.GotoDomLoadedAsync(TestAuthDefaults.BuildSignInUrl(sessionId));

        if (response == null || !response.Ok)
        {
            await context.DisposeAsync();
            throw new InvalidOperationException($"Test sign-in failed with HTTP status {response?.Status}.");
        }

        return (context, page);
    }

    public async Task DisposeAsync()
    {
        if (_browser != null)
        {
            await _browser.DisposeAsync();
            _browser = null;
        }

        _playwright?.Dispose();
        _playwright = null;

        await Host.DisposeAsync();
    }
}
