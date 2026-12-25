using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.Modularity;
using Xunit;

namespace SuperAbp.Exam.Blazor;

public class ExamAdminBlazorModuleAuthenticationTests
{
    [Fact]
    public async Task Configures_Cookie_And_Remote_Oidc_Authentication_Schemes()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
            [
                new KeyValuePair<string, string?>("AuthServer:Authority", "https://localhost:44386"),
                new KeyValuePair<string, string?>("AuthServer:RequireHttpsMetadata", "true"),
                new KeyValuePair<string, string?>("AuthServer:ClientId", "Exam_BlazorServerTiered"),
                new KeyValuePair<string, string?>("AuthServer:ClientSecret", "test-secret")
            ])
            .Build();

        services.AddSingleton<IConfiguration>(configuration);
        var context = new ServiceConfigurationContext(services);
        var module = new global::SuperAbp.Exam.Admin.Blazor.ExamAdminBlazorModule();
        InvokeConfigureAuthentication(module, context);

        await using var provider = services.BuildServiceProvider();
        var schemeProvider = provider.GetRequiredService<IAuthenticationSchemeProvider>();
        var schemes = await schemeProvider.GetAllSchemesAsync();

        schemes.ShouldContain(scheme => scheme.Name == "Cookies");
        schemes.ShouldContain(scheme => scheme.Name == "oidc");

        var oidcOptions = provider.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<OpenIdConnectOptions>>()
            .Get("oidc");
        oidcOptions.Authority.ShouldBe("https://localhost:44386");
        oidcOptions.ClientId.ShouldBe("Exam_BlazorServerTiered");
        oidcOptions.ClientSecret.ShouldBe("test-secret");
        oidcOptions.PushedAuthorizationBehavior.ShouldBe(PushedAuthorizationBehavior.Disable);
    }

    [Fact]
    public void Configures_ForwardedHeaders_With_Cloudflare_Ranges_When_Enabled()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
            [
                new KeyValuePair<string, string?>("Cloudflare:Enabled", "true"),
                new KeyValuePair<string, string?>("Cloudflare:IPv4Ranges:0", "173.245.48.0/20"),
                new KeyValuePair<string, string?>("Cloudflare:IPv6Ranges:0", "2400:cb00::/32")
            ])
            .Build();

        var options = global::SuperAbp.Exam.Admin.Blazor.ExamAdminBlazorModule.BuildForwardedHeadersOptions(configuration);

        options.ForwardedHeaders.ShouldBe(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
        options.RequireHeaderSymmetry.ShouldBeFalse();
        options.KnownIPNetworks.ShouldContain(System.Net.IPNetwork.Parse("173.245.48.0/20"));
        options.KnownIPNetworks.ShouldContain(System.Net.IPNetwork.Parse("2400:cb00::/32"));
    }

    private static void InvokeConfigureAuthentication(
        global::SuperAbp.Exam.Admin.Blazor.ExamAdminBlazorModule module,
        ServiceConfigurationContext context)
    {
        var method = typeof(global::SuperAbp.Exam.Admin.Blazor.ExamAdminBlazorModule)
            .GetMethod("ConfigureAuthentication", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("ConfigureAuthentication method was not found.");

        if (method.GetParameters().Length != 2)
        {
            throw new InvalidOperationException("ConfigureAuthentication must accept the configuration.");
        }

        method.Invoke(module, [context, context.Services.GetConfiguration()]);
    }
}
