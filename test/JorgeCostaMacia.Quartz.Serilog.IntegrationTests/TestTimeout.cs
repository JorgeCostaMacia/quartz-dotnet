namespace JorgeCostaMacia.Quartz.Serilog.IntegrationTests;

/// <summary>
/// The longest time an integration test runs. A test that hangs fails with its name after it, and the run goes on,
/// so the CI log names the test instead of the job ending at its own time limit with no log.
/// </summary>
internal static class TestTimeout
{
    /// <summary>Three minutes: the tests wait for a container and a few fires, which take seconds on a CI runner.</summary>
    public const int Milliseconds = 180000;
}
