using System.Diagnostics;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MasterRad.Api.Testing;

/// <summary>
/// Measures a query with the database profiler. Unlike explain(), it describes the execution that really happened,
/// so the query runs only once and writes can be measured too.
/// </summary>
public class MongoQueryMeter(IMongoDatabase database, MongoCpuClock cpuClock)
{
    private const string ProfileCollection = "system.profile";

    /// <param name="query">
    /// Must pass the given comment to the operation, which is how its profiler entries are found, and read
    /// the result to its end.
    /// </param>
    /// <param name="collections">The collections whose size is reported.</param>
    public async Task<(T Result, string Command, QueryMetrics Metrics)> MeasureAsync<T>(
        Func<string, Task<T>> query, string[] collections, bool isWrite, CancellationToken cancellationToken)
    {
        var comment = $"MasterRad-{Guid.NewGuid():N}";
        var byComment = new BsonDocument("command.comment", comment);

        var hadProfile = (await (await database.ListCollectionNamesAsync(cancellationToken: cancellationToken))
            .ToListAsync(cancellationToken)).Contains(ProfileCollection);
        var previous = await RunAsync(new BsonDocument("profile", -1), cancellationToken);
        await RunAsync(new BsonDocument { ["profile"] = 2, ["filter"] = byComment }, cancellationToken);

        T result;
        TimeSpan elapsed;
        TimeSpan? cpu;
        long diskBytes;
        try
        {
            var diskBefore = await GetDiskBytesReadAsync(cancellationToken);
            var cpuBefore = await cpuClock.ReadAsync(cancellationToken);
            var start = Stopwatch.GetTimestamp();
            result = await query(comment);
            elapsed = Stopwatch.GetElapsedTime(start);
            cpu = await cpuClock.ReadAsync(cancellationToken) - cpuBefore;
            diskBytes = await GetDiskBytesReadAsync(cancellationToken) - diskBefore;
        }
        finally
        {
            await RunAsync(new BsonDocument
            {
                ["profile"] = previous["was"],
                ["slowms"] = previous["slowms"],
                ["sampleRate"] = previous["sampleRate"],
                ["filter"] = previous.GetValue("filter", "unset")
            }, CancellationToken.None);
        }

        // One entry for the query itself and one for every further batch of rows (getMore).
        var profile = database.GetCollection<BsonDocument>(ProfileCollection);
        var entries = await profile.Find(byComment).Sort("{ $natural: 1 }").ToListAsync(cancellationToken);
        if (!hadProfile)
        {
            await database.DropCollectionAsync(ProfileCollection, cancellationToken);
        }

        // The profiler knows whether this query read from disk, but counts the data after decompression.
        // The server counts the bytes really read, but for all its work, so it is used only if the query did read.
        var uncompressedBytes = entries.Sum(BytesRead);

        if (isWrite)
        {
            // Sizes are updated when data is written to disk, which otherwise happens once a minute.
            await FlushAsync(cancellationToken);
        }

        return (result, Describe(entries[0]), new QueryMetrics(
            Math.Round(elapsed.TotalMilliseconds, 3),
            ServerTimeMs: entries.Sum(e => Number(e, "millis")),
            LogicalReads: entries.Sum(e => Number(e, "docsExamined")),
            LogicalReadsUnit: "documents examined",
            CpuTimeMs: cpu?.TotalMilliseconds,
            PhysicalReadsKb: uncompressedBytes == 0 ? 0 : Math.Round(diskBytes / 1024.0, 1),
            StorageSizeKb: await GetStorageSizeKbAsync(collections, cancellationToken),
            [
                $"plan: {entries[0].GetValue("planSummary", "-")}",
                $"index keys examined: {entries.Sum(e => Number(e, "keysExamined"))}",
                $"batches: {entries.Count}",
                $"read from disk, after decompression: {uncompressedBytes / 1024.0:F1} KB"
            ]));
    }

    /// <summary>Writes all changes to the data files.</summary>
    public Task FlushAsync(CancellationToken cancellationToken) =>
        database.Client.GetDatabase("admin").RunCommandAsync<BsonDocument>(
            new BsonDocument("fsync", 1), cancellationToken: cancellationToken);

    private async Task<long> GetDiskBytesReadAsync(CancellationToken cancellationToken)
    {
        var status = await RunAsync(new BsonDocument("serverStatus", 1), cancellationToken);
        return status["wiredTiger"]["block-manager"]["bytes read"].ToInt64();
    }

    private async Task<double> GetStorageSizeKbAsync(string[] collections, CancellationToken cancellationToken)
    {
        double bytes = 0;
        foreach (var collection in collections)
        {
            var stats = await RunAsync(new BsonDocument("collStats", collection), cancellationToken);
            bytes += Number(stats, "storageSize") + Number(stats, "totalIndexSize");
        }

        return bytes / 1024;
    }

    private Task<BsonDocument> RunAsync(BsonDocument command, CancellationToken cancellationToken) =>
        database.RunCommandAsync<BsonDocument>(command, cancellationToken: cancellationToken);

    /// <summary>The command as the server received it, without the driver's technical fields.</summary>
    private static string Describe(BsonDocument entry)
    {
        var command = entry["command"].AsBsonDocument;
        var fields = command.Where(e => e.Name is not ("comment" or "lsid" or "$db" or "cursor" or "txnNumber"));

        return $"{entry["ns"].AsString.Split('.', 2)[1]}: {new BsonDocument(fields).ToJson()}";
    }

    private static long Number(BsonDocument document, string name) =>
        document.TryGetValue(name, out var value) && value.IsNumeric ? value.ToInt64() : 0;

    private static long BytesRead(BsonDocument entry) =>
        entry.TryGetValue("storage", out var storage)
        && storage.AsBsonDocument.TryGetValue("data", out var data)
            ? Number(data.AsBsonDocument, "bytesRead")
            : 0;
}
