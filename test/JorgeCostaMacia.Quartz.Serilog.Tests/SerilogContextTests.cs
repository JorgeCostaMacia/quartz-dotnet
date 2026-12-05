using JorgeCostaMacia.Quartz.Serilog.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace JorgeCostaMacia.Quartz.Serilog.Tests;

public sealed class SerilogContextTests
{
    // Obsolete, kept until the next major: it still registers what it always did.
    [Fact]
    public void AddSerilogContext_OnAnEmptyServiceCollection_RegistersBothListenersAsSingletons()
    {
        ServiceCollection services = new ServiceCollection();

#pragma warning disable CS0618
        services.AddSerilogContext();
#pragma warning restore CS0618

        ServiceDescriptor jobs = Assert.Single(services, e => e.ServiceType == typeof(JobsLoggerListener));
        ServiceDescriptor triggers = Assert.Single(services, e => e.ServiceType == typeof(TriggerLoggerListener));
        Assert.Equal(ServiceLifetime.Singleton, jobs.Lifetime);
        Assert.Equal(ServiceLifetime.Singleton, triggers.Lifetime);
    }
}
