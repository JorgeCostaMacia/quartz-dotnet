using System.Collections.Concurrent;
using JorgeCostaMacia.Quartz.Domain;
using Quartz;

namespace JorgeCostaMacia.Quartz.Serilog.IntegrationTests.Support;

/// <summary>A job that does real (brief) work, so the execution has a non-zero run time to observe.</summary>
internal sealed class DelayJob : IJob
{
    public async ValueTask Execute(
        IJobExecutionContext context,
        CancellationToken cancellationToken
    ) => await Task.Delay(TimeSpan.FromMilliseconds(30), cancellationToken);
}

/// <summary>A job that runs for three seconds, longer than the interval of the trigger that overlaps it.</summary>
internal sealed class SlowJob : IJob
{
    public async ValueTask Execute(
        IJobExecutionContext context,
        CancellationToken cancellationToken
    ) => await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
}

/// <summary>A job that throws a plain exception, so the listener's error path sees a real Quartz-wrapped
/// fault.</summary>
internal sealed class ThrowingJob : IJob
{
    public async ValueTask Execute(
        IJobExecutionContext context,
        CancellationToken cancellationToken
    )
    {
        await Task.Yield();

        throw new InvalidOperationException("boom");
    }
}

/// <summary>A job that reads its trace identifiers with <c>GetString</c> and keeps what it read.</summary>
internal sealed class TraceReadingJob : IJob
{
    /// <summary>What the last execution read under each key.</summary>
    public static readonly ConcurrentDictionary<string, string?> Read = new ConcurrentDictionary<string, string?>();

    public ValueTask Execute(
        IJobExecutionContext context,
        CancellationToken cancellationToken
    )
    {
        Read[JobTrace.AggregateIdKey] =
            context.MergedJobDataMap.GetString(JobTrace.AggregateIdKey);
        Read[JobTrace.CorrelationIdKey] =
            context.MergedJobDataMap.GetString(JobTrace.CorrelationIdKey);

        return ValueTask.CompletedTask;
    }
}
