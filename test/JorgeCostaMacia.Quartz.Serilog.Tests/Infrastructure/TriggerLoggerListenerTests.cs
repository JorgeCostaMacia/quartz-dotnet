using JorgeCostaMacia.Quartz.Domain;
using JorgeCostaMacia.Quartz.Serilog.Infrastructure;
using JorgeCostaMacia.Quartz.Serilog.Tests.Support;
using Microsoft.Extensions.Logging;
using Quartz;
using Quartz.Extensibility;
using Serilog;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace JorgeCostaMacia.Quartz.Serilog.Tests.Infrastructure;

public sealed class TriggerLoggerListenerTests
{
    private readonly CapturingSink _sink = new CapturingSink();

    private TriggerLoggerListener Listener()
        => new TriggerLoggerListener(
            new SerilogLoggerFactory(
                new LoggerConfiguration()
                    .MinimumLevel.Verbose()
                    .Enrich.FromLogContext()
                    .WriteTo.Sink(_sink)
                    .CreateLogger())
                .CreateLogger<TriggerLoggerListener>());

    [Fact]
    public async Task TriggerFired_LogsInformation_WithFixedMessageAndContext()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);

        await Listener().TriggerFired(context.Trigger, context, TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        Assert.Equal("TriggerFired", logEvent.MessageTemplate.Text);
        Assert.Equal(LogEventLevel.Information, logEvent.Level);
        Assert.Equal("\"trigger-1\"", logEvent.Properties["Trigger"].ToString());
        Assert.True(logEvent.Properties.ContainsKey("AggregateId"));
    }

    [Fact]
    public async Task VetoJobExecution_NeverVetoes_AndLogsInformation()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);

        bool vetoed = await Listener().VetoJobExecution(
            context.Trigger,
            context,
            TestContext.Current.CancellationToken);

        Assert.False(vetoed);
        LogEvent logEvent = Assert.Single(_sink.Events);
        Assert.Equal("VetoJobExecution", logEvent.MessageTemplate.Text);
        Assert.Equal(LogEventLevel.Information, logEvent.Level);
    }

    [Fact]
    public async Task TriggerMisfired_LogsError_WithFreshTrace()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);

        await Listener().TriggerMisfired(context.Trigger, context.Scheduler, TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        Assert.Equal("TriggerMisfired", logEvent.MessageTemplate.Text);
        Assert.Equal(LogEventLevel.Error, logEvent.Level);
        Assert.Equal("\"trigger-1\"", logEvent.Properties["Trigger"].ToString());
        Assert.Equal("\"job-1\"", logEvent.Properties["Job"].ToString());
        // which scheduler missed it, from the scheduler Quartz passes in
        Assert.Equal($"\"{context.Scheduler.SchedulerName}\"", logEvent.Properties["Scheduler"].ToString());
        // nothing seeded: the trace is minted for the event
        Assert.True(logEvent.Properties.ContainsKey("AggregateId"));
    }

    // Producers seed the trace on the job; the misfire logs that trace, not a fresh one.
    [Fact]
    public async Task TriggerMisfired_WithATraceOnTheJob_LogsThatTrace()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);
        JobTrace seeded = new JobTrace(Guid.NewGuid(), Guid.NewGuid());
        IJobDetail job = JobBuilder.Create<JobExecutionContextFake.NoOpJob>()
            .WithIdentity("job-2", "orders")
            .StoreDurably()
            .Build();
        seeded.Put(job.JobDataMap);
        await context.Scheduler.AddJob(job, AddJobOptions.Replacing, TestContext.Current.CancellationToken);
        ITrigger trigger = TriggerBuilder.Create().ForJob(job).WithIdentity("trigger-2", "orders").Build();

        await Listener().TriggerMisfired(trigger, context.Scheduler, TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        Assert.Equal(seeded.AggregateId, ((ScalarValue)logEvent.Properties["AggregateId"]).Value);
        Assert.Equal(seeded.CorrelationId, ((ScalarValue)logEvent.Properties["CorrelationId"]).Value);
    }

    // A firing that OverlapPolicy.Skip dropped: the trigger's next fire time is the firing that did not run.
    [Fact]
    public async Task TriggerSkipped_LogsWarning_WithTheFiringThatDidNotRun()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);
        DateTimeOffset dropped = new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);
        ((IMutableTrigger)context.Trigger).NextFireTimeUtc = dropped;

        await Listener().TriggerSkipped(context.Trigger, context.Scheduler, TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        Assert.Equal("TriggerSkipped", logEvent.MessageTemplate.Text);
        Assert.Equal(LogEventLevel.Warning, logEvent.Level);
        Assert.Equal("\"trigger-1\"", logEvent.Properties["Trigger"].ToString());
        Assert.Equal("\"job-1\"", logEvent.Properties["Job"].ToString());
        Assert.Equal($"\"{context.Scheduler.SchedulerName}\"", logEvent.Properties["Scheduler"].ToString());
        Assert.Equal(dropped.UtcDateTime, ((ScalarValue)logEvent.Properties["ScheduleTime"]).Value);
    }

    // Producers seed the trace on the job; the skip logs that trace, as the misfire does.
    [Fact]
    public async Task TriggerSkipped_WithATraceOnTheJob_LogsThatTrace()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);
        JobTrace seeded = new JobTrace(Guid.NewGuid(), Guid.NewGuid());
        IJobDetail job = JobBuilder.Create<JobExecutionContextFake.NoOpJob>()
            .WithIdentity("job-2", "orders")
            .StoreDurably()
            .Build();
        seeded.Put(job.JobDataMap);
        await context.Scheduler.AddJob(job, AddJobOptions.Replacing, TestContext.Current.CancellationToken);
        ITrigger trigger = TriggerBuilder.Create().ForJob(job).WithIdentity("trigger-2", "orders").Build();

        await Listener().TriggerSkipped(trigger, context.Scheduler, TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        Assert.Equal(seeded.AggregateId, ((ScalarValue)logEvent.Properties["AggregateId"]).Value);
        Assert.Equal(seeded.CorrelationId, ((ScalarValue)logEvent.Properties["CorrelationId"]).Value);
    }

    // The data is the job's map with the trigger's on top, the way a firing merges them, written as an object.
    [Fact]
    public async Task TriggerMisfired_LogsTheJobDataWithTheTriggersOnTop()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);
        IJobDetail job = JobBuilder.Create<JobExecutionContextFake.NoOpJob>()
            .WithIdentity("job-2", "orders")
            .UsingJobData("Topic", "orders.created")
            .UsingJobData("Body", "from-the-job")
            .StoreDurably()
            .Build();
        await context.Scheduler.AddJob(job, AddJobOptions.Replacing, TestContext.Current.CancellationToken);
        ITrigger trigger = TriggerBuilder.Create()
            .ForJob(job)
            .WithIdentity("trigger-2", "orders")
            .UsingJobData("Body", "from-the-trigger")
            .Build();

        await Listener().TriggerMisfired(trigger, context.Scheduler, TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        DictionaryValue data = Assert.IsType<DictionaryValue>(logEvent.Properties["JobData"]);
        Assert.Equal(2, data.Elements.Count);
        Assert.Equal("orders.created", Value(data, "Topic"));
        Assert.Equal("from-the-trigger", Value(data, "Body"));
        // the job and the trigger are left as they were
        Assert.Equal("from-the-job", job.JobDataMap.GetString("Body"));
        Assert.Single(trigger.JobDataMap);
    }

    private static object? Value(
        DictionaryValue data,
        string key
    ) => ((ScalarValue)data.Elements.Single(element => Equals(element.Key.Value, key)).Value).Value;

    [Fact]
    public async Task TriggerComplete_LogsInformation_WithTheSchedulerInstruction()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);

        await Listener().TriggerComplete(
            context.Trigger,
            context,
            SchedulerInstruction.NoInstruction,
            TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        Assert.Equal("TriggerComplete", logEvent.MessageTemplate.Text);
        Assert.Equal(LogEventLevel.Information, logEvent.Level);
        Assert.True(logEvent.Properties.ContainsKey("TriggerResult"));
    }
    // A warning, not an error: the failure was the job listener's error already, and this one only says
    // no further attempt is coming. The root cause rides along, not the JobExecutionException wrapper.
    [Fact]
    public async Task TriggerRetriesExhausted_LogsWarning_WithTheRootCause()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);
        InvalidOperationException cause = new InvalidOperationException("the broker is down");

        await Listener().TriggerRetriesExhausted(
            context.Trigger,
            context,
            new JobExecutionException(cause),
            TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        Assert.Equal("TriggerRetriesExhausted", logEvent.MessageTemplate.Text);
        Assert.Equal(LogEventLevel.Warning, logEvent.Level);
        Assert.Same(cause, logEvent.Exception);
        Assert.Equal("\"trigger-1\"", logEvent.Properties["Trigger"].ToString());
    }

    // The other side of the two ?. guards: Quartz leaves ScheduledFireTimeUtc empty on a manual
    // trigger and NextFireTimeUtc empty on a one-shot, so both have to log as null rather than throw.
    [Fact]
    public async Task TriggerFired_WithTheTimestampsFlipped_LogsThemAsTheyCome()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);
        JobExecutionContextFake flipped = context.WithFlippedTimestamps();

        await Listener().TriggerFired(flipped.Trigger, flipped, TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        Assert.Null(((ScalarValue)logEvent.Properties["ScheduleTime"]).Value);
        Assert.NotNull(((ScalarValue)logEvent.Properties["NextFireTime"]).Value);
    }
}
