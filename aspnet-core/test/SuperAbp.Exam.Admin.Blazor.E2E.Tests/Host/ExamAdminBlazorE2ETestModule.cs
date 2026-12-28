using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SuperAbp.Exam.Admin.Blazor.E2E.Auth;
using SuperAbp.Exam.EntityFrameworkCore;
using Volo.Abp;
using Volo.Abp.AspNetCore.Mvc.Libs;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.FeatureManagement;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Security.Claims;
using Volo.Abp.Uow;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Host;

[DependsOn(
    typeof(ExamAdminBlazorModule),
    typeof(AbpEntityFrameworkCoreSqliteModule)
)]
public class ExamAdminBlazorE2ETestModule : AbpModule
{
    private SqliteConnection? _sqliteKeeperConnection;

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<FeatureManagementOptions>(options =>
        {
            options.SaveStaticFeaturesToDatabase = false;
            options.IsDynamicFeatureStoreEnabled = false;
        });

        Configure<PermissionManagementOptions>(options =>
        {
            options.SaveStaticPermissionsToDatabase = false;
            options.IsDynamicPermissionStoreEnabled = false;
        });

        Configure<AbpBackgroundJobOptions>(options =>
        {
            options.IsJobExecutionEnabled = false;
        });

        Configure<AbpMvcLibsOptions>(options =>
        {
            options.CheckLibs = false;
        });

        context.Services.AddAlwaysDisableUnitOfWorkTransaction();

        ConfigureInMemorySqlite(context.Services);
        ConfigureTestSeedData(context.Services);
        ConfigureTestAuthentication(context.Services);
        context.Services.AddSingleton<RebusNotificationEventCollector>();
    }

    private void ConfigureInMemorySqlite(IServiceCollection services)
    {
        var dbName = $"ExamAdminBlazorE2E_{Guid.NewGuid():N}";
        var connectionString = $"Data Source={dbName};Mode=Memory;Cache=Shared";

        _sqliteKeeperConnection = new SqliteConnection(connectionString);
        _sqliteKeeperConnection.Open();

        var dbContextOptions = new DbContextOptionsBuilder<ExamDbContext>()
            .UseSqlite(connectionString)
            .Options;

        using (var dbContext = new ExamDbContext(dbContextOptions))
        {
            dbContext.GetService<IRelationalDatabaseCreator>().CreateTables();
        }

        Configure<AbpDbContextOptions>(options =>
        {
            options.Configure(dbCtx =>
            {
                dbCtx.DbContextOptions.UseSqlite(connectionString);
            });
        });
    }

    private static void ConfigureTestSeedData(IServiceCollection services)
    {
        services.AddSingleton<ExamTestData>();
        services.AddTransient<ExamTestDataSeedContributor>();
        services.Configure<AbpDataSeedOptions>(options =>
        {
            options.Contributors.TryAdd<ExamTestDataSeedContributor>();
        });
    }

    private static void ConfigureTestAuthentication(IServiceCollection services)
    {
        services.AddSingleton<TestAuthSessionStore>();
        services.Replace(ServiceDescriptor.Transient<IPermissionChecker, TestPermissionChecker>());

        services.PostConfigure<AuthenticationOptions>(options =>
        {
            options.DefaultScheme = TestAuthDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = TestAuthDefaults.AuthenticationScheme;
            options.DefaultForbidScheme = TestAuthDefaults.AuthenticationScheme;
        });

        services.PostConfigure<CookieAuthenticationOptions>(TestAuthDefaults.AuthenticationScheme, options =>
        {
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.Events.OnValidatePrincipal = _ => Task.CompletedTask;
        });

        services.Configure<AbpClaimsPrincipalFactoryOptions>(options =>
        {
            options.IsDynamicClaimsEnabled = false;
        });
    }

    public override void OnApplicationShutdown(ApplicationShutdownContext context)
    {
        _sqliteKeeperConnection?.Dispose();
        _sqliteKeeperConnection = null;
    }
}
