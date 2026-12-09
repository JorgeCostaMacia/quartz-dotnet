using Quartz;

namespace JorgeCostaMacia.Quartz.Domain;

/// <summary>
/// The trace identity of a Quartz job execution: the <see cref="AggregateId"/>/<see cref="CorrelationId"/>
/// pair every observer of the same execution shares.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="GetOrCreate(IJobExecutionContext)"/> is the single place that stores the pair in an execution: it
/// reads the identifiers from the firing's data map, creates the missing ones, and puts them back — so job
/// listeners, trigger listeners, event publishers and the job itself all converge on the same identifiers
/// <b>regardless of who runs first</b>. The get-or-create is idempotent: there is no registration-order contract
/// between observers. <see cref="Create"/> mints a pair for a producer to seed on a job, and
/// <see cref="Read(JobDataMap)"/> completes a pair for its caller alone, writing nothing.
/// </para>
/// <para>
/// The identifiers live in a <see cref="JobDataMap"/> under the <see cref="AggregateIdKey"/> and
/// <see cref="CorrelationIdKey"/> keys, the same names the rest of the <c>JorgeCostaMacia.*</c> ecosystem
/// uses for message and log correlation. A value is read when it is a <see cref="Guid"/> or the text of
/// one, and written as text, so a store that keeps job data as strings (<c>StoreJobDataAsStrings</c>)
/// accepts it and a job that reads it with <c>GetString</c> gets it.
/// </para>
/// <para>
/// A value already in the map is never replaced. A value that is not a <see cref="Guid"/> (for example
/// <c>"order-42"</c>) stays as it is, and the trace uses a fresh identifier in its place, which this
/// observer alone sees: the key belongs to the trace, so a producer that writes something else there
/// loses the shared identifier, not its own data.
/// </para>
/// </remarks>
public sealed record JobTrace
{
    /// <summary>The key of the <see cref="AggregateId"/> in a <see cref="JobDataMap"/>.</summary>
    public const string AggregateIdKey = "AggregateId";

    /// <summary>The key of the <see cref="CorrelationId"/> in a <see cref="JobDataMap"/>.</summary>
    public const string CorrelationIdKey = "CorrelationId";

    /// <summary>
    /// Unique identifier of this execution's subject, minted when absent from the context.
    /// </summary>
    public Guid AggregateId { get; init; }

    /// <summary>
    /// Identifier correlating this execution with the wider workflow; defaults to
    /// <see cref="AggregateId"/> when absent from the context.
    /// </summary>
    public Guid CorrelationId { get; init; }

    /// <summary>Initializes the trace with the given identifiers.</summary>
    /// <param name="aggregateId">The execution subject's unique identifier.</param>
    /// <param name="correlationId">The workflow correlation identifier.</param>
    public JobTrace(
        Guid aggregateId,
        Guid correlationId
    )
    {
        AggregateId = aggregateId;
        CorrelationId = correlationId;
    }

    /// <summary>
    /// Mints a fresh trace. The correlation defaults to the aggregate id. A producer that schedules a job can
    /// seed it with <see cref="Put(JobDataMap)"/>, so every observer of the firing shares it.
    /// </summary>
    /// <returns>A new <see cref="JobTrace"/>.</returns>
    public static JobTrace Create()
    {
        Guid aggregateId = Guid.CreateVersion7();

        return new JobTrace(
            aggregateId,
            aggregateId);
    }

    /// <summary>
    /// Reads the trace identifiers from the execution context, minting the missing ones, and puts
    /// them back so every later reader of the same execution gets the same pair. Idempotent —
    /// calling it from several listeners in any order always converges on the first minted values.
    /// </summary>
    /// <param name="context">The job execution context the trace travels in.</param>
    /// <returns>The execution's <see cref="JobTrace"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    public static JobTrace GetOrCreate(IJobExecutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        JobDataMap map = context.MergedJobDataMap;
        JobTrace trace = Read(map);

        // Only an absent key is written: a value already there, a Guid or not, stays as it is.
        map.TryAdd(AggregateIdKey, trace.AggregateId.ToString());
        map.TryAdd(CorrelationIdKey, trace.CorrelationId.ToString());

        return trace;
    }

    /// <summary>
    /// Reads the trace identifiers from a data map without changing it, minting the missing ones for the
    /// caller alone. For an observer that has no execution context to share them through, such as a trigger
    /// misfire, which reads the map of the trigger and its job.
    /// </summary>
    /// <param name="map">The data map to read.</param>
    /// <returns>The <see cref="JobTrace"/> the map holds, completed with fresh identifiers.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="map"/> is <see langword="null"/>.</exception>
    public static JobTrace Read(JobDataMap map)
    {
        ArgumentNullException.ThrowIfNull(map);

        Guid aggregateId = Identifier(map, AggregateIdKey) ?? Guid.CreateVersion7();
        Guid correlationId = Identifier(map, CorrelationIdKey) ?? aggregateId;

        return new JobTrace(
            aggregateId,
            correlationId);
    }

    /// <summary>
    /// Writes this trace into a data map as text, replacing what the keys held. A producer seeds a job or a
    /// trigger with it before it schedules them: <c>JobTrace.Create().Put(job.JobDataMap)</c>.
    /// </summary>
    /// <param name="map">The data map to write to.</param>
    /// <exception cref="ArgumentNullException"><paramref name="map"/> is <see langword="null"/>.</exception>
    public void Put(JobDataMap map)
    {
        ArgumentNullException.ThrowIfNull(map);

        map[AggregateIdKey] = AggregateId.ToString();
        map[CorrelationIdKey] = CorrelationId.ToString();
    }

    /// <summary>Reads one identifier: a <see cref="Guid"/>, or the text of one.</summary>
    /// <param name="map">The data map to read.</param>
    /// <param name="key">The key of the identifier.</param>
    /// <returns>The identifier, or <see langword="null"/> when the key is absent or holds something else.</returns>
    private static Guid? Identifier(
        JobDataMap map,
        string key
    ) => map.TryGetValue(key, out object? value)
        ? value switch
        {
            Guid guid => guid,
            string text when Guid.TryParse(text, out Guid parsed) => parsed,
            _ => null,
        }
        : null;
}
