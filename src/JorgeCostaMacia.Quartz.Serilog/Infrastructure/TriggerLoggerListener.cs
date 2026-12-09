using JorgeCostaMacia.Quartz.Domain;
using Microsoft.Extensions.Logging;
using Quartz;
using Serilog.Context;
using Serilog.Core;
using Serilog.Core.Enrichers;

namespace JorgeCostaMacia.Quartz.Serilog.Infrastructure;

/// <summary>
/// Quartz trigger listener that logs every trigger transition with a <b>fixed, low-cardinality
/// message</b> (<c>TriggerFired</c> / <c>VetoJobExecution</c> / <c>TriggerMisfired</c> / <c>TriggerSkipped</c> /
/// <c>TriggerRetriesExhausted</c> / <c>TriggerComplete</c>) and pushes everything variable — scheduler,
/// job, trigger, data, times and the <see cref="JobTrace"/> identifiers — through the Serilog log context.
/// </summary>
/// <remarks>
/// <para>
/// A misfire is logged at <see cref="LogLevel.Error"/>: the trigger missed its scheduled time (the
/// scheduler was down or thread-starved), which operators usually want to alert on. A misfire
/// carries no execution context, so its trace identifiers are read from the job's and the trigger's data,
/// and only a missing one is minted for the log event.
/// </para>
/// <para>
/// <see cref="VetoJobExecution"/> only observes — it always returns <see langword="false"/> (never
/// vetoes) and logs the consultation.
/// </para>
/// </remarks>
public sealed class TriggerLoggerListener : ITriggerListener
{
    private readonly ILogger<TriggerLoggerListener> _logger;

    /// <summary>Creates the listener over the logger it emits through.</summary>
    /// <param name="logger">The logger.</param>
    public TriggerLoggerListener(ILogger<TriggerLoggerListener> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc/>
    public string Name => nameof(TriggerLoggerListener);

    /// <summary>Logs <c>TriggerFired</c> at <see cref="LogLevel.Information"/> when the trigger fires.</summary>
    /// <param name="trigger">The fired trigger.</param>
    /// <param name="context">The execution context.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    public ValueTask TriggerFired(
        ITrigger trigger,
        IJobExecutionContext context,
        CancellationToken cancellationToken = default
    )
    {
        using (PushProperties(context))
        {
            _logger.LogInformation("TriggerFired");
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>Logs <c>VetoJobExecution</c> at <see cref="LogLevel.Information"/> and never vetoes.</summary>
    /// <param name="trigger">The fired trigger.</param>
    /// <param name="context">The execution context.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns><see langword="false"/>, always — this listener only observes.</returns>
    public ValueTask<bool> VetoJobExecution(
        ITrigger trigger,
        IJobExecutionContext context,
        CancellationToken cancellationToken = default
    )
    {
        using (PushProperties(context))
        {
            _logger.LogInformation("VetoJobExecution");
        }

        return ValueTask.FromResult(false);
    }

    /// <summary>
    /// Logs <c>TriggerMisfired</c> at <see cref="LogLevel.Error"/> — the trigger missed its scheduled
    /// fire time. There is no execution context here, so the data is the job's map with the trigger's on top,
    /// as a firing would merge them, and the trace identifiers are read from it with
    /// <see cref="JobTrace.Read(JobDataMap)"/>: a trace the producer seeded on the job or the trigger is the
    /// one logged, and only a missing one is minted. The scheduler, trigger and job come from what Quartz passes
    /// in; the times, fire identity and retry state belong to a firing that never happened, so they are absent.
    /// </summary>
    /// <param name="trigger">The misfired trigger.</param>
    /// <param name="scheduler">The scheduler the trigger belongs to.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    public async ValueTask TriggerMisfired(
        ITrigger trigger,
        IScheduler scheduler,
        CancellationToken cancellationToken = default
    )
    {
        using (LogContext.Push(await UnfiredProperties(trigger, scheduler, cancellationToken)))
        {
            _logger.LogError("TriggerMisfired");
        }
    }

    /// <summary>
    /// Logs <c>TriggerSkipped</c> at <see cref="LogLevel.Warning"/> — a firing of a trigger with
    /// <see cref="OverlapPolicy.Skip"/> came due while an earlier firing still ran, and was dropped. The application
    /// chose to skip, but the event says that the job runs longer than its interval. Nothing ran, so the data is the
    /// same as for <see cref="TriggerMisfired"/>, and <c>ScheduleTime</c> is the firing that did not run.
    /// </summary>
    /// <param name="trigger">The trigger, as it was when the firing was dropped.</param>
    /// <param name="scheduler">The scheduler the trigger belongs to.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    public async ValueTask TriggerSkipped(
        ITrigger trigger,
        IScheduler scheduler,
        CancellationToken cancellationToken = default
    )
    {
        using (LogContext.Push(await UnfiredProperties(trigger, scheduler, cancellationToken)))
        using (LogContext.PushProperty("ScheduleTime", trigger.NextFireTimeUtc?.UtcDateTime))
        {
            _logger.LogWarning("TriggerSkipped");
        }
    }

    /// <summary>Logs <c>TriggerComplete</c> at <see cref="LogLevel.Information"/>, including the scheduler's resulting
    /// instruction.</summary>
    /// <param name="trigger">The completed trigger.</param>
    /// <param name="context">The execution context.</param>
    /// <param name="triggerInstructionCode">The instruction the trigger returned to the scheduler.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    public ValueTask TriggerComplete(
        ITrigger trigger,
        IJobExecutionContext context,
        SchedulerInstruction triggerInstructionCode,
        CancellationToken cancellationToken = default
    )
    {
        using (PushProperties(context))
        using (LogContext.PushProperty("TriggerResult", triggerInstructionCode))
        {
            _logger.LogInformation("TriggerComplete");
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Logs <c>TriggerRetriesExhausted</c> at <see cref="LogLevel.Warning"/>, with the root cause
    /// attached, when a trigger with a retry policy stops retrying a failed firing. The failure itself
    /// was already logged at <see cref="LogLevel.Error"/> by <see cref="JobsLoggerListener"/>; this is
    /// the event that says no further attempt is coming.
    /// </summary>
    /// <param name="trigger">The trigger that gave up.</param>
    /// <param name="context">The execution context of the last attempt.</param>
    /// <param name="exception">The exception the last attempt ended with.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    public ValueTask TriggerRetriesExhausted(
        ITrigger trigger,
        IJobExecutionContext context,
        JobExecutionException exception,
        CancellationToken cancellationToken = default
    )
    {
        using (PushProperties(context))
        {
            _logger.LogWarning(exception.GetBaseException(), "TriggerRetriesExhausted");
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// The properties of a firing that did not run (a misfire or a skip): the trace read from the data with
    /// <see cref="JobTrace.Read(JobDataMap)"/>, the scheduler, the trigger, the job and the data. The caller pushes
    /// them: the log context flows into an awaited method, never back out of it.
    /// </summary>
    /// <param name="trigger">The trigger whose firing did not run.</param>
    /// <param name="scheduler">The scheduler the trigger belongs to.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The enrichers to push.</returns>
    private static async ValueTask<ILogEventEnricher[]> UnfiredProperties(
        ITrigger trigger,
        IScheduler scheduler,
        CancellationToken cancellationToken
    )
    {
        JobDataMap data = await MisfireData(trigger, scheduler, cancellationToken);
        JobTrace trace = JobTrace.Read(data);

        return new ILogEventEnricher[]
        {
            new PropertyEnricher("AggregateId", trace.AggregateId),
            new PropertyEnricher("CorrelationId", trace.CorrelationId),
            new PropertyEnricher("Scheduler", scheduler.SchedulerName),
            new PropertyEnricher("Trigger", trigger.Key.Name),
            new PropertyEnricher("TriggerGroup", trigger.Key.Group),
            new PropertyEnricher("Job", trigger.JobKey.Name),
            new PropertyEnricher("JobGroup", trigger.JobKey.Group),
            new PropertyEnricher("JobData", JobData.Of(data), destructureObjects: true)
        };
    }

    /// <summary>
    /// The data of a trigger whose firing did not run: its job's map with the trigger's on top, the way a firing
    /// merges them. When the store cannot give the job, the trigger's map alone, so the event is still logged.
    /// </summary>
    /// <param name="trigger">The trigger whose firing did not run.</param>
    /// <param name="scheduler">The scheduler the trigger belongs to.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A new map; neither the job's nor the trigger's is changed.</returns>
    private static async ValueTask<JobDataMap> MisfireData(
        ITrigger trigger,
        IScheduler scheduler,
        CancellationToken cancellationToken
    )
    {
        JobDataMap data = new JobDataMap();

        try
        {
            IJobDetail? job = await scheduler.GetJobDetail(trigger.JobKey, cancellationToken);

            if (job is not null)
            {
                Copy(job.JobDataMap, data);
            }
        }
        catch (SchedulerException)
        {
            // The store is unreachable: log the misfire with the data the trigger carries.
        }

        Copy(trigger.JobDataMap, data);

        return data;
    }

    /// <summary>Copies every entry of one data map into another, replacing the keys it already holds.</summary>
    /// <param name="from">The map to copy.</param>
    /// <param name="to">The map to copy into.</param>
    private static void Copy(
        JobDataMap from,
        JobDataMap to
    )
    {
        foreach (KeyValuePair<string, object?> entry in from)
        {
            to[entry.Key] = entry.Value;
        }
    }

    /// <summary>Pushes the execution's variable data — trace identifiers, scheduler, job, trigger, data, times, fire
    /// identity, retry state and recovery state — into the log context, in a single native push.</summary>
    /// <param name="context">The execution context.</param>
    /// <returns>A disposable that pops the pushed properties.</returns>
    private static IDisposable PushProperties(IJobExecutionContext context)
    {
        JobTrace trace = JobTrace.GetOrCreate(context);

        return LogContext.Push(
            new PropertyEnricher("AggregateId", trace.AggregateId),
            new PropertyEnricher("CorrelationId", trace.CorrelationId),
            new PropertyEnricher("Scheduler", context.Scheduler.SchedulerName),
            new PropertyEnricher("Trigger", context.Trigger.Key.Name),
            new PropertyEnricher("TriggerGroup", context.Trigger.Key.Group),
            new PropertyEnricher("Job", context.JobDetail.Key.Name),
            new PropertyEnricher("JobGroup", context.JobDetail.Key.Group),
            new PropertyEnricher("JobData", JobData.Of(context.MergedJobDataMap), destructureObjects: true),
            new PropertyEnricher("ScheduleTime", context.ScheduledFireTimeUtc?.UtcDateTime),
            new PropertyEnricher("FireTime", context.FireTimeUtc.UtcDateTime),
            new PropertyEnricher("NextFireTime", context.NextFireTimeUtc?.UtcDateTime),
            new PropertyEnricher("RefireCount", context.RefireCount),
            new PropertyEnricher("RetryAttempt", context.RetryAttempt),
            new PropertyEnricher("FireInstanceId", context.FireInstanceId),
            new PropertyEnricher("Recovering", context.Recovering));
    }
}
