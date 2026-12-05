using JorgeCostaMacia.Quartz.Serilog.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace JorgeCostaMacia.Quartz.Serilog;

/// <summary>
/// Composition root for the <c>JorgeCostaMacia.Quartz.Serilog</c> package.
/// </summary>
public static class SerilogContext
{
    /// <summary>
    /// Registers the Quartz job and trigger log listeners as singletons. Quartz never uses these registrations: it
    /// creates the listeners it attaches itself. Attach them with
    /// <see cref="SerilogQuartzBuilderExtensions.AddSerilogListeners"/> instead.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance so that additional calls can be chained.</returns>
    [Obsolete(
        "Quartz creates the listeners it attaches and never uses these registrations. "
        + "Call AddSerilogListeners() on the Quartz builder instead. This method goes in the next major.")]
    public static IServiceCollection AddSerilogContext(this IServiceCollection services)
    {
        services
            .AddSerilogInfrastructureContext();

        return services;
    }
}
