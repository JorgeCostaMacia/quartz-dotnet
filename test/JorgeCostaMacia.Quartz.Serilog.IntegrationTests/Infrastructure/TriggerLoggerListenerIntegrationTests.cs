using JorgeCostaMacia.Quartz.Domain;
using JorgeCostaMacia.Quartz.Serilog.IntegrationTests.Support;
using Quartz;
using Serilog.Events;

namespace JorgeCostaMacia.Quartz.Serilog.IntegrationTests.Infrastructure;

public sealed class TriggerLoggerListenerIntegrationTests
{
    [Fact(Timeout = TestTimeout.Milliseconds)]
    public async Task Trigger_FiresAndCompletes_WithTheSchedulerInstructionAndNoNextFire()
    {
        await using SchedulerHarness harness = await SchedulerHarness.StartAsync(TestContext.Current.CancellationToken);

        await harness.RunOnceAsync<DelayJob>(TestContext.Current.CancellationToken);

        IReadOnlyList<LogEvent> events = harness.Sink.Snapshot();
        LogEvent fired = Assert.Single(events, logEvent => logEvent.MessageTemplate.Text == "TriggerFired");
        LogEvent complete = Assert.Single(events, logEvent => logEvent.MessageTemplate.Text == "TriggerComplete");

        Assert.Equal(LogEventLevel.Information, fired.Level);
        Assert.Equal(LogEventLevel.Information, complete.Level);

        // the scheduler's resulting instruction rides on the completion event
        Assert.True(complete.Properties.ContainsKey("TriggerResult"));

        // a one-shot trigger has no next fire once complete
        Assert.True(complete.Properties.ContainsKey("NextFireTime"));
        Assert.Null(((ScalarValue)complete.Properties["NextFireTime"]).Value);

        // a regular fire is not a persisted retry, and both callbacks carry the counter
        Assert.Equal(0, Assert.IsType<int>(((ScalarValue)fired.Properties["RetryAttempt"]).Value));
        Assert.Equal(0, Assert.IsType<int>(((ScalarValue)complete.Properties["RetryAttempt"]).Value));
    }

    // A trigger that starts in the past misfires. The misfire logs the trace the producer seeded on the job, the
    // same trace every callback of the firing that follows logs, and the job reads it back as text.
    [Fact(Timeout = TestTimeout.Milliseconds)]
    public async Task Misfire_WithATraceSeededOnTheJob_LogsItOnEveryEvent()
    {
        await using SchedulerHarness harness = await SchedulerHarness.StartAsync(TestContext.Current.CancellationToken);
        JobTrace seeded = new JobTrace(Guid.NewGuid(), Guid.NewGuid());
        IJobDetail job = JobBuilder.Create<TraceReadingJob>().WithIdentity("job-late", "orders").Build();
        seeded.Put(job.JobDataMap);
        ITrigger trigger = TriggerBuilder.Create()
            .ForJob(job)
            .WithIdentity("trigger-late", "orders")
            .StartAt(DateTimeOffset.UtcNow.AddMinutes(-10))
            .Build();

        await harness.RunAsync(job, trigger, TestContext.Current.CancellationToken);

        IReadOnlyList<LogEvent> events = harness.Sink.Snapshot();
        LogEvent misfired = Assert.Single(events, logEvent => logEvent.MessageTemplate.Text == "TriggerMisfired");
        Assert.Equal(LogEventLevel.Error, misfired.Level);
        Assert.All(
            events,
            logEvent =>
            {
                Assert.Equal(seeded.AggregateId, ((ScalarValue)logEvent.Properties["AggregateId"]).Value);
                Assert.Equal(seeded.CorrelationId, ((ScalarValue)logEvent.Properties["CorrelationId"]).Value);
            });
        Assert.Equal(seeded.AggregateId.ToString(), TraceReadingJob.Read[JobTrace.AggregateIdKey]);
        Assert.Equal(seeded.CorrelationId.ToString(), TraceReadingJob.Read[JobTrace.CorrelationIdKey]);
    }

    // A job that runs longer than the interval of its Skip trigger: the firings that come due while it runs are
    // dropped, and each one is logged as skipped, not as misfired.
    [Fact(Timeout = TestTimeout.Milliseconds)]
    public async Task Overlap_WithTheSkipPolicy_LogsTheDroppedFiringAsSkipped()
    {
        await using SchedulerHarness harness = await SchedulerHarness.StartAsync(
            TestContext.Current.CancellationToken,
            threads: 4);
        IJobDetail job = JobBuilder.Create<SlowJob>().WithIdentity("job-slow", "orders").Build();
        ITrigger trigger = TriggerBuilder.Create()
            .ForJob(job)
            .WithIdentity("trigger-slow", "orders")
            .StartNow()
            .WithSimpleSchedule(schedule => schedule.WithInterval(TimeSpan.FromSeconds(1)).RepeatForever())
            .WithOverlapPolicy(OverlapPolicy.Skip)
            .Build();

        await harness.RunUntilAsync(job, trigger, "TriggerSkipped", TestContext.Current.CancellationToken);

        IReadOnlyList<LogEvent> events = harness.Sink.Snapshot();
        LogEvent skipped = events.First(logEvent => logEvent.MessageTemplate.Text == "TriggerSkipped");
        Assert.Equal(LogEventLevel.Warning, skipped.Level);
        Assert.Equal("\"trigger-slow\"", skipped.Properties["Trigger"].ToString());
        Assert.DoesNotContain(events, logEvent => logEvent.MessageTemplate.Text == "TriggerMisfired");
    }

    // With nothing seeded, the trigger listener mints the trace on TriggerFired, and the job listener and the job
    // itself read the same one: the job gets it as text.
    [Fact(Timeout = TestTimeout.Milliseconds)]
    public async Task Firing_WithNoTrace_SharesTheMintedTraceWithTheJobListenerAndTheJob()
    {
        await using SchedulerHarness harness = await SchedulerHarness.StartAsync(TestContext.Current.CancellationToken);
        IJobDetail job = JobBuilder.Create<TraceReadingJob>().WithIdentity("job-fresh", "orders").Build();
        ITrigger trigger = TriggerBuilder.Create()
            .ForJob(job)
            .WithIdentity("trigger-fresh", "orders")
            .StartNow()
            .Build();

        await harness.RunAsync(job, trigger, TestContext.Current.CancellationToken);

        IReadOnlyList<LogEvent> events = harness.Sink.Snapshot();
        object? aggregateId = ((ScalarValue)events[0].Properties["AggregateId"]).Value;
        Assert.Equal(5, events.Count);
        Assert.All(
            events,
            logEvent => Assert.Equal(aggregateId, ((ScalarValue)logEvent.Properties["AggregateId"]).Value));
        Assert.Equal(aggregateId?.ToString(), TraceReadingJob.Read[JobTrace.AggregateIdKey]);
        Assert.IsType<DictionaryValue>(events[0].Properties["JobData"]);
    }
}
