using JorgeCostaMacia.Quartz.Serilog.Infrastructure;
using JorgeCostaMacia.Quartz.Serilog.Tests.Support;
using Microsoft.Extensions.Logging;
using Quartz;
using Serilog;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace JorgeCostaMacia.Quartz.Serilog.Tests.Infrastructure;

public sealed class JobsLoggerListenerTests
{
    private readonly CapturingSink _sink = new CapturingSink();

    private JobsLoggerListener Listener()
        => new JobsLoggerListener(
            new SerilogLoggerFactory(
                new LoggerConfiguration()
                    .MinimumLevel.Verbose()
                    .Enrich.FromLogContext()
                    .WriteTo.Sink(_sink)
                    .CreateLogger())
                .CreateLogger<JobsLoggerListener>());

    [Fact]
    public async Task JobToBeExecuted_LogsInformation_WithFixedMessageAndContext()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);

        await Listener().JobToBeExecuted(context, TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        Assert.Equal("JobToBeExecuted", logEvent.MessageTemplate.Text);   // fixed, low-cardinality message
        Assert.Equal(LogEventLevel.Information, logEvent.Level);
        Assert.Equal("\"job-1\"", logEvent.Properties["Job"].ToString());
        Assert.Equal("\"orders\"", logEvent.Properties["JobGroup"].ToString());
        Assert.Equal("\"trigger-1\"", logEvent.Properties["Trigger"].ToString());
        Assert.True(logEvent.Properties.ContainsKey("Scheduler"));
        Assert.True(logEvent.Properties.ContainsKey("AggregateId"));
        Assert.True(logEvent.Properties.ContainsKey("CorrelationId"));
        Assert.True(logEvent.Properties.ContainsKey("FireTime"));
        // the native per-fire correlation id
        Assert.Equal("\"fire-1\"", logEvent.Properties["FireInstanceId"].ToString());
        // run time is not known until the job completes
        Assert.False(logEvent.Properties.ContainsKey("JobRunTime"));
    }

    [Fact]
    public async Task JobExecutionVetoed_WhenATriggerListenerVetoes_LogsAWarning()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);

        await Listener().JobExecutionVetoed(context, TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        Assert.Equal("JobExecutionVetoed", logEvent.MessageTemplate.Text);
        Assert.Equal(LogEventLevel.Warning, logEvent.Level);
    }

    [Fact]
    public async Task JobWasExecuted_Clean_LogsInformation()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);

        await Listener().JobWasExecuted(context, jobException: null, TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        Assert.Equal("JobWasExecuted", logEvent.MessageTemplate.Text);
        Assert.Equal(LogEventLevel.Information, logEvent.Level);
        Assert.Null(logEvent.Exception);
        // run time is pushed for the completed event
        Assert.True(logEvent.Properties.ContainsKey("JobRunTime"));
    }

    [Fact]
    public async Task JobWasExecuted_WithException_LogsError_WithTheRootCause()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);
        InvalidOperationException cause = new InvalidOperationException("boom");

        await Listener().JobWasExecuted(
            context,
            new JobExecutionException(cause),
            TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        // same fixed message; the level carries the outcome
        Assert.Equal("JobWasExecuted", logEvent.MessageTemplate.Text);
        Assert.Equal(LogEventLevel.Error, logEvent.Level);
        Assert.Same(cause, logEvent.Exception);   // the root cause, not the Quartz wrapper
    }

    [Fact]
    public async Task JobWasExecuted_AfterJobToBeExecutedOnTheSameExecution_LogsTheSameTrace()
    {
        // whoever observes the same execution reads the same identifiers — no ordering contract.
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);
        JobsLoggerListener listener = Listener();

        await listener.JobToBeExecuted(context, TestContext.Current.CancellationToken);
        await listener.JobWasExecuted(context, jobException: null, TestContext.Current.CancellationToken);

        Assert.Equal(2, _sink.Events.Count);
        Assert.Equal(
            _sink.Events[0].Properties["AggregateId"].ToString(),
            _sink.Events[1].Properties["AggregateId"].ToString());
        Assert.Equal(
            _sink.Events[0].Properties["CorrelationId"].ToString(),
            _sink.Events[1].Properties["CorrelationId"].ToString());
    }
    // JobData is an object, one property per key, with the values whole, so a search can filter on JobData.<key>.
    [Fact]
    public async Task JobToBeExecuted_LogsTheJobDataAsAnObject()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);
        string body = new string('x', 4096);
        context.MergedJobDataMap["Topic"] = "orders.created";
        context.MergedJobDataMap["Body"] = body;

        await Listener().JobToBeExecuted(context, TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        DictionaryValue data = Assert.IsType<DictionaryValue>(logEvent.Properties["JobData"]);
        Assert.Equal("orders.created", Value(data, "Topic"));
        Assert.Equal(body, Value(data, "Body"));
        // the trace the listener added travels in the same map, as text
        Assert.Equal(
            ((ScalarValue)logEvent.Properties["AggregateId"]).Value!.ToString(),
            Value(data, "AggregateId"));
    }

    [Fact]
    public async Task JobToBeExecuted_WithTheTimestampsFlipped_LogsThemAsTheyCome()
    {
        JobExecutionContextFake context = await JobExecutionContextFake.Create(TestContext.Current.CancellationToken);
        JobExecutionContextFake flipped = context.WithFlippedTimestamps();

        await Listener().JobToBeExecuted(flipped, TestContext.Current.CancellationToken);

        LogEvent logEvent = Assert.Single(_sink.Events);
        Assert.Null(((ScalarValue)logEvent.Properties["ScheduleTime"]).Value);
        Assert.NotNull(((ScalarValue)logEvent.Properties["NextFireTime"]).Value);
    }

    private static object? Value(
        DictionaryValue data,
        string key
    ) => ((ScalarValue)data.Elements.Single(element => Equals(element.Key.Value, key)).Value).Value;
}
