using Quartz;

namespace JorgeCostaMacia.Quartz.Serilog.Infrastructure;

/// <summary>
/// Extensions for <see cref="IQuartzBuilder"/> that attach the Serilog log listeners.
/// </summary>
/// <remarks>
/// An extension on the builder of the host's own <c>AddQuartz</c> call, not an <c>Add…</c> facade: what the
/// host composes stays visible in its <c>Program</c>, the same shape as
/// <c>JorgeCostaMacia.Quartz.Infrastructure.QuartzBuilderExtensions.WithPostgresDefaults</c>.
/// </remarks>
public static class SerilogQuartzBuilderExtensions
{
    /// <summary>
    /// Attaches the <see cref="JobsLoggerListener"/> and the <see cref="TriggerLoggerListener"/> to every job and
    /// trigger of the scheduler. Quartz creates both from the container when it builds the scheduler, so they need
    /// no registration of their own.
    /// </summary>
    /// <param name="builder">The Quartz builder to configure.</param>
    /// <returns>The same <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The listeners write through <c>Microsoft.Extensions.Logging</c> and push their properties with Serilog's
    /// <c>LogContext</c>. The properties reach a sink only when the host routes its logging to Serilog
    /// (<c>AddSerilog</c>) and its logger has <c>Enrich.FromLogContext()</c>; with any other provider, only the
    /// fixed message is written.
    /// </remarks>
    /// <example>
    /// <code>
    /// builder.Services.AddQuartz(quartz => quartz
    ///     .WithPostgresDefaults("orders", "Scheduler", "quartz")
    ///     .AddSerilogListeners());
    /// </code>
    /// </example>
    public static IQuartzBuilder AddSerilogListeners(this IQuartzBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddJobListener<JobsLoggerListener>();
        builder.AddTriggerListener<TriggerLoggerListener>();

        return builder;
    }
}
