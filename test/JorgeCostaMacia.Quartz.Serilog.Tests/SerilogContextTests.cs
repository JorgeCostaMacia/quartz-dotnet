using JorgeCostaMacia.Quartz.Serilog.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace JorgeCostaMacia.Quartz.Serilog.Tests;

public sealed class SerilogContextTests
{
    // Obsolete, kept until the next major: it still registers what it always did. The test is obsolete too, so the
    // call raises no warning, and it goes with the method.
    [Fact]
    [Obsolete("Tests AddSerilogContext, which goes in the next major.")]
    public void AddSerilogContext_OnAnEmptyServiceCollection_RegistersBothListenersAsSingletons()
    {
        ServiceCollection services = new ServiceCollection();

        services.AddSerilogContext();

        ServiceDescriptor jobs = Assert.Single(services, e => e.ServiceType == typeof(JobsLoggerListener));
        ServiceDescriptor triggers = Assert.Single(services, e => e.ServiceType == typeof(TriggerLoggerListener));
        Assert.Equal(ServiceLifetime.Singleton, jobs.Lifetime);
        Assert.Equal(ServiceLifetime.Singleton, triggers.Lifetime);
    }
}
