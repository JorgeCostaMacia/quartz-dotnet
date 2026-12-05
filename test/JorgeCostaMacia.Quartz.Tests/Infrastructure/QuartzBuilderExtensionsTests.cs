using JorgeCostaMacia.Quartz.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Quartz;

namespace JorgeCostaMacia.Quartz.Tests.Infrastructure;

/// <summary>
/// The clustered Postgres store configuration, the same for every host that calls it. It is an
/// <see cref="IQuartzBuilder"/> extension rather than a one-call bootstrap, so the host keeps writing its
/// own <c>AddQuartz</c> and the composition stays visible where it happens.
/// </summary>
public sealed class QuartzBuilderExtensionsTests
{
    private static ServiceProvider Provider(
        string instance = "orders",
        string connection = "Scheduler",
        string schema = "quartz"
    )
    {
        ServiceCollection services = new ServiceCollection();
        services.AddQuartz(quartz => quartz.WithPostgresDefaults(instance, connection, schema));

        return services.BuildServiceProvider();
    }

    [Fact]
    public void WithPostgresDefaults_ReturnsTheSameBuilder_SoItChains()
    {
        ServiceCollection services = new ServiceCollection();
        IQuartzBuilder? captured = null;
        IQuartzBuilder? returned = null;

        services.AddQuartz(quartz =>
        {
            captured = quartz;
            returned = quartz.WithPostgresDefaults("orders", "Scheduler", "quartz");
        });

        Assert.NotNull(captured);
        Assert.Same(captured, returned);
    }

    // The identity the store rows carry: the instance name keeps two schedulers sharing a database apart,
    // and the instance id has to differ per replica or clustering fires a trigger twice.
    [Fact]
    public void WithPostgresDefaults_WithAnInstanceName_NamesTheSchedulerAndUsesTheMachineAsInstanceId()
    {
        QuartzSchedulerOptions options = Provider(instance: "orders")
            .GetRequiredService<IOptions<QuartzSchedulerOptions>>().Value;

        Assert.Equal("orders", options.InstanceName);
        Assert.Equal(Environment.MachineName, options.InstanceId);
    }

    [Fact]
    public void WithPostgresDefaults_WithAnotherInstanceName_TakesThatName()
    {
        QuartzSchedulerOptions options = Provider(instance: "billing")
            .GetRequiredService<IOptions<QuartzSchedulerOptions>>().Value;

        Assert.Equal("billing", options.InstanceName);
    }

    // How long the history is kept is the host's call: the store alone leaves Quartz's own bounds.
    [Fact]
    public void WithPostgresDefaults_WithoutHistoryOptions_LeavesQuartzOwnBounds()
    {
        ExecutionHistoryOptions options = Provider()
            .GetRequiredService<IOptions<ExecutionHistoryOptions>>().Value;

        Assert.Equal(new ExecutionHistoryOptions().Retention, options.Retention);
        Assert.Equal(new ExecutionHistoryOptions().MaxEntriesPerScheduler, options.MaxEntriesPerScheduler);
    }

    // The connection string is resolved by name, so a name that is not in the host's ConnectionStrings
    // section fails the scheduler's start rather than leaving it pointing nowhere. No Postgres needed:
    // it never gets as far as connecting.
    [Fact]
    public async Task WithPostgresDefaults_WithAnUnresolvableConnectionName_FailsTheSchedulerStart()
    {
        ISchedulerFactory factory = Provider(connection: "DoesNotExist").GetRequiredService<ISchedulerFactory>();

        SchedulerConfigException exception = await Assert.ThrowsAsync<SchedulerConfigException>(
            async () => await factory.GetScheduler(TestContext.Current.CancellationToken));

        Assert.Contains("DoesNotExist", exception.Message);
    }

    // A blank argument would only fail at the scheduler's start, as a prefix of "." or a nameless store.
    [Theory]
    [InlineData("", "Scheduler", "quartz", "instance")]
    [InlineData(" ", "Scheduler", "quartz", "instance")]
    [InlineData("orders", "", "quartz", "connection")]
    [InlineData("orders", "Scheduler", "", "schema")]
    [InlineData("orders", "Scheduler", "quartz.", "schema")]
    public void WithPostgresDefaults_WithABadArgument_ThrowsNamingIt(
        string instance,
        string connection,
        string schema,
        string parameter
    )
    {
        ServiceCollection services = new ServiceCollection();

        ArgumentException exception = Assert.ThrowsAny<ArgumentException>(
            () => services.AddQuartz(quartz => quartz.WithPostgresDefaults(instance, connection, schema)));

        Assert.Equal(parameter, exception.ParamName);
    }

    [Fact]
    public void WithPostgresDefaults_WithANullBuilder_Throws()
        => Assert.Throws<ArgumentNullException>(
            "builder",
            () => global::JorgeCostaMacia.Quartz.Infrastructure.QuartzBuilderExtensions.WithPostgresDefaults(
                null!,
                "orders", "Scheduler", "quartz"));
}
