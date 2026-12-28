using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rebus.Activation;
using Rebus.Config;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor;
using Volo.Abp.EventBus.Rebus;
using Volo.Abp.Modularity;
using Xunit;

namespace SuperAbp.Exam.Blazor;

public class ExamAdminBlazorModuleEventBusTests
{
    [Fact]
    public void Depends_On_AbpEventBusRebusModule()
    {
        var dependedModules = AbpModuleHelper.FindDependedModuleTypes(typeof(ExamAdminBlazorModule));

        dependedModules.ShouldContain(typeof(AbpEventBusRebusModule));
    }

    [Fact]
    public void Configures_Default_Admin_Input_Queue_Name()
    {
        var options = PreConfigureRebusOptions(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = "Host=localhost;Database=exam;Username=postgres;Password=postgres"
        });

        options.InputQueueName.ShouldBe("exam-eventbus-admin");
        options.Configurer.ShouldNotBeNull();
    }

    [Fact]
    public void Supports_Custom_Input_Queue_Name_And_InMemory_Transport()
    {
        var options = PreConfigureRebusOptions(new Dictionary<string, string?>
        {
            ["EventBus:Rebus:InputQueueName"] = "exam-eventbus-admin-test",
            ["EventBus:Rebus:UseInMemory"] = "true"
        });

        options.InputQueueName.ShouldBe("exam-eventbus-admin-test");
        options.Configurer.ShouldNotBeNull();

        using var activator = new BuiltinHandlerActivator();
        var configurer = Configure.With(activator);
        options.Configurer!(configurer);
        using var bus = configurer.Start();
        bus.ShouldNotBeNull();
    }

    private static AbpRebusEventBusOptions PreConfigureRebusOptions(Dictionary<string, string?> values)
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        services.AddSingleton<IConfiguration>(configuration);

        var context = new ServiceConfigurationContext(services);
        var module = new ExamAdminBlazorModule();
        module.PreConfigureServices(context);

        return services.ExecutePreConfiguredActions<AbpRebusEventBusOptions>();
    }
}
