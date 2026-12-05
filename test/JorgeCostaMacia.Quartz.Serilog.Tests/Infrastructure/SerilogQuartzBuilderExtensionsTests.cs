using JorgeCostaMacia.Quartz.Serilog.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Quartz;

namespace JorgeCostaMacia.Quartz.Serilog.Tests.Infrastructure;

public sealed class SerilogQuartzBuilderExtensionsTests
{
    // The scheduler that the container builds has both listeners, with no other registration: Quartz creates them.
    [Fact]
    public async Task AddSerilogListeners_AttachesBothListenersToTheScheduler()
    {
        ServiceCollection services = new ServiceCollection();
        services
            .AddLogging()
            .AddQuartz(quartz => quartz
                .ConfigureScheduler(options => options.InstanceName = $"test-{Guid.NewGuid():N}")
                .UseInMemoryStore()
                .AddSerilogListeners());

        await using ServiceProvider provider = services.BuildServiceProvider();
        IScheduler scheduler = await provider
            .GetRequiredService<ISchedulerFactory>()
            .GetScheduler(TestContext.Current.CancellationToken);

        try
        {
            Assert.IsType<JobsLoggerListener>(
                scheduler.ListenerManager.GetJobListener(nameof(JobsLoggerListener)));
            Assert.IsType<TriggerLoggerListener>(
                scheduler.ListenerManager.GetTriggerListener(nameof(TriggerLoggerListener)));
        }
        finally
        {
            await scheduler.Shutdown(waitForJobsToComplete: false, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public void AddSerilogListeners_WithANullBuilder_Throws()
        => Assert.Throws<ArgumentNullException>(
            "builder",
            () => SerilogQuartzBuilderExtensions.AddSerilogListeners(null!));
}
