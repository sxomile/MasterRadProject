using System.Diagnostics;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MasterRad.Api.Testing;

/// <summary>
/// Reads the CPU time used so far by the mongod process. MongoDB reports CPU time per query only on Linux,
/// and Windows gives a service's CPU time to an ordinary user only through performance counters.
/// </summary>
public class MongoCpuClock(IMongoClient client)
{
    private const string Category = "Process";

    private PerformanceCounter? _counter;
    private bool _initialized;

    /// <returns>Null if the server is on another machine or the counter is not available.</returns>
    public async Task<TimeSpan?> ReadAsync(CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            if (!_initialized)
            {
                var status = await client.GetDatabase("admin").RunCommandAsync<BsonDocument>(
                    new BsonDocument("serverStatus", 1), cancellationToken: cancellationToken);
                var isLocal = status["host"].AsString.Split(':')[0]
                    .Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase);

                _counter = isLocal ? FindCounter(status["pid"].ToInt64()) : null;
                _initialized = true;
            }

            // The raw value is the total CPU time in units of 100 ns, the same unit as TimeSpan ticks.
            return _counter is null ? null : TimeSpan.FromTicks(_counter.RawValue);
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            // For example after a restart of MongoDB: look the process up again next time.
            _initialized = false;
            return null;
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static PerformanceCounter? FindCounter(long processId)
    {
        var names = new PerformanceCounterCategory(Category).GetInstanceNames()
            .Where(name => name.StartsWith("mongod", StringComparison.OrdinalIgnoreCase));

        foreach (var name in names)
        {
            using var id = new PerformanceCounter(Category, "ID Process", name, readOnly: true);
            if (id.RawValue == processId)
            {
                return new PerformanceCounter(Category, "% Processor Time", name, readOnly: true);
            }
        }

        return null;
    }
}
