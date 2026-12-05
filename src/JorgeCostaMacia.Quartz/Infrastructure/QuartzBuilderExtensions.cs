using Quartz;

namespace JorgeCostaMacia.Quartz.Infrastructure;

/// <summary>
/// Extensions for <see cref="IQuartzBuilder"/> that apply a clustered Postgres store configuration.
/// </summary>
/// <remarks>
/// Kept as an <see cref="IQuartzBuilder"/> extension (not a hidden <c>Add…</c> facade) so the host's own
/// <c>AddQuartz</c> call stays visible in its <c>Program</c> while the policy lives here — the same shape
/// as http-dotnet's options extensions.
/// </remarks>
public static class QuartzBuilderExtensions
{
    /// <summary>
    /// Applies a clustered Postgres store, the same for every host that calls it: the machine name as the
    /// instance id, a simple type loader, the ADO store on Postgres with job data stored as strings, the
    /// System.Text.Json serializer, and the execution history kept in the store's own database.
    /// </summary>
    /// <param name="builder">The Quartz builder to configure.</param>
    /// <param name="instance">
    /// The scheduler's name — the identity its rows carry in the store, so two schedulers sharing a
    /// database stay apart (e.g. <c>retry</c> for a bus retry store, the app's own name for a job host).
    /// </param>
    /// <param name="connection">
    /// The <b>name</b> of the connection string, resolved by Quartz from the host's
    /// <c>ConnectionStrings</c> section. A name that does not resolve fails the scheduler's start with a
    /// <c>SchedulerConfigException</c> naming it, so the host does not come up with a store it cannot reach.
    /// </param>
    /// <param name="schema">
    /// The schema holding the store tables, without a trailing dot — it is appended here, so a caller
    /// cannot forget it and end up pointing at another schema. Note that this is Quartz's
    /// <c>TablePrefix</c>, which <b>replaces</b> its <c>QRTZ_</c> default rather than adding to it: with
    /// <c>quartz</c> the store reads <c>quartz.TRIGGERS</c> and <c>quartz.JOB_DETAILS</c>, not
    /// <c>quartz.QRTZ_TRIGGERS</c>.
    /// The schema itself is not created: <c>ProvisionSchema()</c> creates the tables, never the schema
    /// holding them, and Quartz 4 validates their presence when the scheduler starts.
    /// </param>
    /// <returns>The same <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="instance"/>, <paramref name="connection"/> or <paramref name="schema"/> is null, empty or
    /// white space, or <paramref name="schema"/> ends with a dot.
    /// </exception>
    /// <remarks>
    /// Clustering is on, which is what lets several replicas share one store without firing a trigger
    /// twice; it requires the rows' instance ids to differ, hence the machine name. In a container the machine
    /// name is the container's hostname, so it is unique per replica and the same after a restart, which lets a
    /// restarted node take its own state back at once. It assumes one scheduler process per machine or container:
    /// two processes of the same scheduler on one host would share an id. Job data is stored as
    /// strings rather than a serialized blob — the setting Quartz 3 called <c>UseProperties</c> — so the
    /// tables stay readable and a payload written by one version can be read by the next.
    /// <para>
    /// The execution history is on: every node of the cluster records its executions and misfires in
    /// the store's <c>EXECUTION_HISTORY</c> and <c>MISFIRE_HISTORY</c> tables, so the cluster has one
    /// history instead of one per process, and the store trims it itself. How much it keeps is the host's
    /// call, not the store's: Quartz's own bounds apply until the host sets them, and this package's
    /// are <see cref="ExecutionHistoryOptionsExtensions.WithDefaults"/>, passed to
    /// <c>AddQuartzExecutionHistory</c>. The tables are part of the schema the scheduler validates on
    /// start: a store created before Quartz 4.4 needs Quartz's <c>database/migrations/4.2</c>, <c>4.3</c> and
    /// <c>4.4</c> scripts first, one created before 4.6 its <c>4.6</c> scripts, one created before 4.7 its
    /// <c>4.7</c> script, and one created before 4.9 its <c>4.9</c> scripts, the history ones included; the
    /// start fails naming whatever has not been run.
    /// </para>
    /// <para>
    /// Quartz resolves its ADO provider by name when the scheduler starts, and this package depends on
    /// <c>Quartz</c> alone: a host that has not referenced <c>Npgsql</c> fails its start with an
    /// <see cref="ArgumentException"/>.
    /// </para>
    /// </remarks>
    public static IQuartzBuilder WithPostgresDefaults(
        this IQuartzBuilder builder,
        string instance,
        string connection,
        string schema
    )
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(instance);
        ArgumentException.ThrowIfNullOrWhiteSpace(connection);
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);

        if (schema.EndsWith('.'))
        {
            throw new ArgumentException(
                "The schema is given without its trailing dot, which is appended here.",
                nameof(schema));
        }

        builder
            .ConfigureScheduler(options =>
            {
                options.InstanceId = Environment.MachineName;
                options.InstanceName = instance;
            })
            .UseSimpleTypeLoader()
            .UsePersistentStore(store =>
                store
                    .UsePostgres(options => options.ConnectionStringName = connection)
                    .ConfigureStore(options =>
                    {
                        options.TablePrefix = $"{schema}.";
                        options.StoreJobDataAsStrings = true;
                    })
                    .UseClustering()
                    .UseSystemTextJsonSerializer()
                    .UseExecutionHistory()
            );

        return builder;
    }
}
