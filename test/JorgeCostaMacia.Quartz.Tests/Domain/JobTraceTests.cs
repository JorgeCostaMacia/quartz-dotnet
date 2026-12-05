using JorgeCostaMacia.Quartz.Domain;
using JorgeCostaMacia.Quartz.Tests.Support;
using Quartz;

namespace JorgeCostaMacia.Quartz.Tests.Domain;

public sealed class JobTraceTests
{
    [Fact]
    public void Create_MintsAFreshPair_CorrelationDefaultsToTheAggregate()
    {
        JobTrace trace = JobTrace.Create();

        Assert.NotEqual(Guid.Empty, trace.AggregateId);
        Assert.Equal(7, trace.AggregateId.Version);
        Assert.Equal(trace.AggregateId, trace.CorrelationId);
    }

    // Written as text, so a store that keeps job data as strings accepts the map and GetString reads it.
    [Fact]
    public void GetOrCreate_NoIdentifiers_MintsAndStoresThePairAsText()
    {
        JobExecutionContextFake context = new JobExecutionContextFake();

        JobTrace trace = JobTrace.GetOrCreate(context);

        Assert.NotEqual(Guid.Empty, trace.AggregateId);
        Assert.Equal(trace.AggregateId, trace.CorrelationId);
        Assert.Equal(trace.AggregateId.ToString(), context.MergedJobDataMap.GetString(JobTrace.AggregateIdKey));
        Assert.Equal(trace.CorrelationId.ToString(), context.MergedJobDataMap.GetString(JobTrace.CorrelationIdKey));
    }

    [Fact]
    public void GetOrCreate_ExistingGuids_ReturnsThemAndLeavesThemAsTheyAre()
    {
        JobExecutionContextFake context = new JobExecutionContextFake();
        Guid aggregateId = Guid.NewGuid();
        Guid correlationId = Guid.NewGuid();
        context.MergedJobDataMap[JobTrace.AggregateIdKey] = aggregateId;
        context.MergedJobDataMap[JobTrace.CorrelationIdKey] = correlationId;

        JobTrace trace = JobTrace.GetOrCreate(context);

        Assert.Equal(aggregateId, trace.AggregateId);
        Assert.Equal(correlationId, trace.CorrelationId);
        Assert.Equal(aggregateId, context.MergedJobDataMap[JobTrace.AggregateIdKey]);
        Assert.Equal(correlationId, context.MergedJobDataMap[JobTrace.CorrelationIdKey]);
    }

    // The data a store with StoreJobDataAsStrings gives back: the text stays text, in any Guid format.
    [Theory]
    [InlineData("N")]
    [InlineData("D")]
    public void GetOrCreate_ExistingText_ReturnsItAndLeavesItAsText(string format)
    {
        JobExecutionContextFake context = new JobExecutionContextFake();
        Guid aggregateId = Guid.NewGuid();
        Guid correlationId = Guid.NewGuid();
        context.MergedJobDataMap[JobTrace.AggregateIdKey] = aggregateId.ToString(format);
        context.MergedJobDataMap[JobTrace.CorrelationIdKey] = correlationId.ToString(format);

        JobTrace trace = JobTrace.GetOrCreate(context);

        Assert.Equal(aggregateId, trace.AggregateId);
        Assert.Equal(correlationId, trace.CorrelationId);
        Assert.Equal(aggregateId.ToString(format), context.MergedJobDataMap.GetString(JobTrace.AggregateIdKey));
        Assert.Equal(correlationId.ToString(format), context.MergedJobDataMap.GetString(JobTrace.CorrelationIdKey));
    }

    [Fact]
    public void GetOrCreate_ExistingAggregateOnly_CorrelationDefaultsToItAndIsStored()
    {
        JobExecutionContextFake context = new JobExecutionContextFake();
        Guid aggregateId = Guid.NewGuid();
        context.MergedJobDataMap[JobTrace.AggregateIdKey] = aggregateId.ToString();

        JobTrace trace = JobTrace.GetOrCreate(context);

        Assert.Equal(aggregateId, trace.AggregateId);
        Assert.Equal(aggregateId, trace.CorrelationId);
        Assert.Equal(aggregateId.ToString(), context.MergedJobDataMap.GetString(JobTrace.CorrelationIdKey));
    }

    // The key belongs to the trace, but a value that is not a Guid is the producer's data: it stays.
    [Fact]
    public void GetOrCreate_ValuesThatAreNotGuids_LeavesThemAndUsesAFreshPair()
    {
        JobExecutionContextFake context = new JobExecutionContextFake();
        context.MergedJobDataMap[JobTrace.AggregateIdKey] = "order-42";
        context.MergedJobDataMap[JobTrace.CorrelationIdKey] = 42;

        JobTrace trace = JobTrace.GetOrCreate(context);

        Assert.NotEqual(Guid.Empty, trace.AggregateId);
        Assert.Equal(trace.AggregateId, trace.CorrelationId);
        Assert.Equal("order-42", context.MergedJobDataMap[JobTrace.AggregateIdKey]);
        Assert.Equal(42, context.MergedJobDataMap[JobTrace.CorrelationIdKey]);
    }

    [Fact]
    public void GetOrCreate_CalledBySeveralObservers_ConvergesOnTheFirstPair()
    {
        JobExecutionContextFake context = new JobExecutionContextFake();

        JobTrace first = JobTrace.GetOrCreate(context);
        JobTrace second = JobTrace.GetOrCreate(context);

        Assert.Equal(first, second);
    }

    [Fact]
    public void GetOrCreate_WithANullContext_Throws()
        => Assert.Throws<ArgumentNullException>("context", () => JobTrace.GetOrCreate(null!));

    [Fact]
    public void Read_ExistingIdentifiers_ReturnsThemAndLeavesTheMapAsItIs()
    {
        JobDataMap map = new JobDataMap();
        JobTrace seeded = JobTrace.Create();
        seeded.Put(map);

        JobTrace trace = JobTrace.Read(map);

        Assert.Equal(seeded, trace);
        Assert.Equal(2, map.Count);
    }

    [Fact]
    public void Read_NoIdentifiers_MintsAPairWithoutWritingIt()
    {
        JobDataMap map = new JobDataMap();

        JobTrace trace = JobTrace.Read(map);

        Assert.NotEqual(Guid.Empty, trace.AggregateId);
        Assert.Equal(trace.AggregateId, trace.CorrelationId);
        Assert.Empty(map);
    }

    [Fact]
    public void Read_WithANullMap_Throws()
        => Assert.Throws<ArgumentNullException>("map", () => JobTrace.Read(null!));

    // A producer seeds the job before it schedules it; Put replaces whatever the keys held.
    [Fact]
    public void Put_WritesBothIdentifiersAsText()
    {
        JobDataMap map = new JobDataMap { [JobTrace.AggregateIdKey] = "old" };
        JobTrace trace = new JobTrace(Guid.NewGuid(), Guid.NewGuid());

        trace.Put(map);

        Assert.Equal(trace.AggregateId.ToString(), map.GetString(JobTrace.AggregateIdKey));
        Assert.Equal(trace.CorrelationId.ToString(), map.GetString(JobTrace.CorrelationIdKey));
    }

    [Fact]
    public void Put_WithANullMap_Throws()
        => Assert.Throws<ArgumentNullException>("map", () => JobTrace.Create().Put(null!));
}
