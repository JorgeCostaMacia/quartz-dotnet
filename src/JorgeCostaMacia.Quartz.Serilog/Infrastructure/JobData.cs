using Quartz;

namespace JorgeCostaMacia.Quartz.Serilog.Infrastructure;

/// <summary>
/// The <c>JobData</c> property of the log events: the data map as a dictionary.
/// </summary>
/// <remarks>
/// Serilog destructures a <see cref="Dictionary{TKey, TValue}"/> into an object, one property per key, so a
/// search can filter on <c>JobData.&lt;key&gt;</c>. A <see cref="JobDataMap"/> given as it is becomes a list of
/// key and value pairs instead. The values are kept whole.
/// </remarks>
internal static class JobData
{
    /// <summary>Copies a data map into a dictionary that Serilog destructures into an object.</summary>
    /// <param name="map">The data map.</param>
    /// <returns>A copy of the map, key by key.</returns>
    internal static Dictionary<string, object?> Of(JobDataMap map) => new Dictionary<string, object?>(map);
}
