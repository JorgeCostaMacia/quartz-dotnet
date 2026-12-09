using JorgeCostaMacia.Quartz.Domain;
using JorgeCostaMacia.Quartz.Infrastructure;
using JorgeCostaMacia.Quartz.IntegrationTests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Quartz;

namespace JorgeCostaMacia.Quartz.IntegrationTests.Infrastructure;

/// <summary>
/// The store configuration against a real Postgres. Quartz 4 validates the schema when the scheduler
/// starts, so nothing below can be asserted from a fake: the options are only built once the store has
/// connected, and a prefix pointing at tables that do not exist fails the start outright.
/// </summary>
[Collection(nameof(PostgreSqlCollection))]
public sealed class QuartzBuilderExtensionsIntegrationTests
{
    private readonly PostgreSqlFixture _postgres;

    public QuartzBuilderExtensionsIntegrationTests(PostgreSqlFixture postgres)
    {
        _postgres = postgres;
    }

    private ServiceProvider Provider(string instance)
    {
        ServiceCollection services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:Scheduler"] = _postgres.ConnectionString })
            .Build());

        // ProvisionSchema creates the tables under the prefix; the schema holding them is the fixture's.
        services.AddQuartz(quartz => quartz
            .WithPostgresDefaults(instance, "Scheduler", PostgreSqlFixture.Schema)
            .UsePersistentStore(store => store.ProvisionSchema()));

        return services.BuildServiceProvider();
    }

    // The dot appended to the schema is what makes the store read quartz.TRIGGERS rather than the
    // QRTZ_TRIGGERS of Quartz's own default, and the options are only materialized once it connects.
    [Fact(Timeout = TestTimeout.Milliseconds)]
    public async Task WithPostgresDefaults_WithASchemaWithoutADot_AppendsItAndStoresJobDataAsStrings()
    {
        await using ServiceProvider provider = Provider("orders-prefix");

        IScheduler scheduler = await provider.GetRequiredService<ISchedulerFactory>()
            .GetScheduler(TestContext.Current.CancellationToken);

        AdoJobStoreOptions options = provider.GetRequiredService<IOptions<AdoJobStoreOptions>>().Value;
        Assert.Equal($"{PostgreSqlFixture.Schema}.", options.TablePrefix);
        Assert.True(options.StoreJobDataAsStrings);
        Assert.True((await scheduler.GetMetadata(TestContext.Current.CancellationToken)).JobStoreClustered);
    }

    // What the store is for: a scheduled job survives in Postgres and comes back with its data. This is
    // also what StoreJobDataAsStrings changes, so it is the assertion that a deployment relies on.
    [Fact(Timeout = TestTimeout.Milliseconds)]
    public async Task WithPostgresDefaults_OnASharedStore_PersistsAJobAndItsDataAcrossSchedulers()
    {
        await using ServiceProvider firstProvider = Provider("orders-persist");
        IScheduler first = await firstProvider.GetRequiredService<ISchedulerFactory>()
            .GetScheduler(TestContext.Current.CancellationToken);

        IJobDetail job = JobBuilder.Create<NoOpJob>()
            .WithIdentity("message-1:0", "orders")
            .UsingJobData("Topic", "orders.v1")
            .StoreDurably()
            .Build();
        ITrigger trigger = TriggerBuilder.Create()
            .ForJob(job)
            .WithIdentity("message-1:0", "orders")
            .StartAt(DateTimeOffset.UtcNow.AddHours(1))
            .Build();

        await first.ScheduleJob(job, trigger, cancellationToken: TestContext.Current.CancellationToken);

        // A second scheduler over the same store reads what the first wrote — the point of persistence.
        await using ServiceProvider secondProvider = Provider("orders-persist");
        IScheduler second = await secondProvider.GetRequiredService<ISchedulerFactory>()
            .GetScheduler(TestContext.Current.CancellationToken);

        IJobDetail? stored = await second.GetJobDetail(
            new JobKey("message-1:0", "orders"),
            TestContext.Current.CancellationToken);

        Assert.NotNull(stored);
        Assert.Equal("orders.v1", stored.JobDataMap.GetString("Topic"));
    }

    [Fact(Timeout = TestTimeout.Milliseconds)]
    public async Task WithPostgresDefaults_OnTheAdoStore_TurnsTheExecutionHistoryOn()
    {
        await using ServiceProvider provider = Provider("orders-history-option");

        await provider.GetRequiredService<ISchedulerFactory>().GetScheduler(TestContext.Current.CancellationToken);

        Assert.True(provider.GetRequiredService<IOptions<AdoJobStoreOptions>>().Value.ExecutionHistory);
    }

    // The option alone could be on and still record nowhere; a job that runs and leaves its row in
    // EXECUTION_HISTORY is what a dashboard, or an operator with psql, will actually read.
    [Fact(Timeout = TestTimeout.Milliseconds)]
    public async Task WithPostgresDefaults_AfterAJobRuns_RecordsItInTheHistoryTable()
    {
        const string instance = "orders-history-row";
        await using ServiceProvider provider = Provider(instance);
        IScheduler scheduler = await provider.GetRequiredService<ISchedulerFactory>()
            .GetScheduler(TestContext.Current.CancellationToken);

        IJobDetail job = JobBuilder.Create<NoOpJob>().WithIdentity("history-1", "orders").Build();
        ITrigger trigger = TriggerBuilder.Create().ForJob(job).WithIdentity("history-1", "orders").StartNow().Build();

        await scheduler.ScheduleJob(job, trigger, cancellationToken: TestContext.Current.CancellationToken);
        await scheduler.Start(TestContext.Current.CancellationToken);

        long rows = 0;
        for (int attempt = 0; attempt < 100 && rows == 0; attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);

            await using NpgsqlConnection connection = new NpgsqlConnection(_postgres.ConnectionString);
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using NpgsqlCommand command = new NpgsqlCommand(
                $"SELECT count(*) FROM {PostgreSqlFixture.Schema}.execution_history WHERE sched_name = @instance AND job_name = 'history-1' AND succeeded",
                connection);
            command.Parameters.AddWithValue("instance", instance);
            rows = (long)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
        }

        await scheduler.Shutdown(waitForJobsToComplete: true, TestContext.Current.CancellationToken);

        Assert.Equal(1, rows);
    }

    // The store keeps job data as strings: a job that reads its trace and schedules a follow-up with its own map
    // has that map accepted, and the follow-up reads the identifiers back as text.
    [Fact(Timeout = TestTimeout.Milliseconds)]
    public async Task WithPostgresDefaults_AJobThatReadsItsTrace_StoresItsMapAgain()
    {
        await using ServiceProvider provider = Provider("orders-trace");
        IScheduler scheduler = await provider.GetRequiredService<ISchedulerFactory>()
            .GetScheduler(TestContext.Current.CancellationToken);

        IJobDetail job = JobBuilder.Create<TraceJob>().WithIdentity("trace-1", "orders").Build();
        ITrigger trigger = TriggerBuilder.Create().ForJob(job).WithIdentity("trace-1", "orders").StartNow().Build();

        await scheduler.ScheduleJob(job, trigger, cancellationToken: TestContext.Current.CancellationToken);
        await scheduler.Start(TestContext.Current.CancellationToken);

        IJobDetail? next = null;
        for (int attempt = 0; attempt < 100 && next is null; attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);

            next = await scheduler.GetJobDetail(TraceJob.Next, TestContext.Current.CancellationToken);
        }

        await scheduler.Shutdown(waitForJobsToComplete: true, TestContext.Current.CancellationToken);

        Assert.NotNull(next);
        Assert.True(Guid.TryParse(next.JobDataMap.GetString(JobTrace.AggregateIdKey), out Guid aggregateId));
        Assert.Equal(aggregateId.ToString(), next.JobDataMap.GetString(JobTrace.CorrelationIdKey));
    }

    /// <summary>
    /// A job that reads its trace, then stores a follow-up job with its own merged map, the way a job that
    /// reschedules itself does.
    /// </summary>
    internal sealed class TraceJob : IJob
    {
        public static readonly JobKey Next = new JobKey("trace-next", "orders");

        public async ValueTask Execute(
            IJobExecutionContext context,
            CancellationToken cancellationToken
        )
        {
            JobTrace.GetOrCreate(context);

            IJobDetail next = JobBuilder.Create<NoOpJob>()
                .WithIdentity(Next)
                .UsingJobData(context.MergedJobDataMap)
                .StoreDurably()
                .Build();

            await context.Scheduler.AddJob(next, AddJobOptions.Replacing, cancellationToken);
        }
    }

    /// <summary>A job that does nothing: these tests assert persistence and its record, not the job.</summary>
    internal sealed class NoOpJob : IJob
    {
        public ValueTask Execute(
            IJobExecutionContext context,
            CancellationToken cancellationToken
        ) => ValueTask.CompletedTask;
    }
}
