using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace MasterRad.Api.Testing;

/// <summary>Measures a query with SET STATISTICS IO, TIME, which reports the numbers as messages.</summary>
public static partial class SqlQueryMeter
{
    private const int ExecutionTimesMessage = 3612;
    private const int IoMessage = 3615;
    private const double PageKb = 8;

    /// <param name="query">Must read the result to its end; the statistics arrive after the last row.</param>
    /// <param name="tables">The tables whose size is reported.</param>
    public static async Task<(T Result, QueryMetrics Metrics)> MeasureAsync<T>(
        SqlConnection connection, Func<Task<T>> query, string[] tables, CancellationToken cancellationToken)
    {
        var messages = new List<SqlError>();
        void Collect(object sender, SqlInfoMessageEventArgs e) => messages.AddRange(e.Errors.Cast<SqlError>());

        // The numbers are read from the text of the messages, so it has to be in English.
        await ExecuteAsync(
            connection, "SET LANGUAGE us_english; SET STATISTICS IO, TIME ON;", cancellationToken);
        connection.InfoMessage += Collect;

        T result;
        TimeSpan elapsed;
        try
        {
            var start = Stopwatch.GetTimestamp();
            result = await query();
            elapsed = Stopwatch.GetElapsedTime(start);
        }
        finally
        {
            connection.InfoMessage -= Collect;
            await ExecuteAsync(connection, "SET STATISTICS IO, TIME OFF;", CancellationToken.None);
        }

        // A parameterized query reports the statement first and then the whole call; the last message covers both.
        var times = Numbers().Matches(messages.Last(m => m.Number == ExecutionTimesMessage).Message);
        var io = messages.Where(m => m.Number == IoMessage).Select(m => m.Message).ToList();
        var storageSizeKb = await GetStorageSizeKbAsync(connection, tables, cancellationToken);

        return (result, new QueryMetrics(
            Math.Round(elapsed.TotalMilliseconds, 3),
            ServerTimeMs: double.Parse(times[1].Value),
            LogicalReads: io.Sum(message => Sum(message, LogicalReads())),
            LogicalReadsUnit: "8 KB pages",
            CpuTimeMs: double.Parse(times[0].Value),
            PhysicalReadsKb: io.Sum(message => Sum(message, PhysicalReads())) * PageKb,
            storageSizeKb,
            messages.Select(m => Whitespace().Replace(m.Message, " ").Trim()).Where(m => m != "").ToList()));
    }

    private static long Sum(string message, Regex regex) =>
        regex.Matches(message).Sum(match => long.Parse(match.Groups[1].Value));

    private static async Task<double> GetStorageSizeKbAsync(
        SqlConnection connection, string[] tables, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COALESCE(SUM(used_page_count), 0)
            FROM sys.dm_db_partition_stats
            WHERE object_id IN (SELECT OBJECT_ID(value) FROM STRING_SPLIT(@Tables, ','));
            """;

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Tables", string.Join(',', tables));

        return (long)(await command.ExecuteScalarAsync(cancellationToken))! * PageKb;
    }

    private static async Task ExecuteAsync(SqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    // Both include the separately counted LOB pages; the "page server" counters exist only in Azure.
    [GeneratedRegex(@"(?<!page server )logical reads (\d+)")]
    private static partial Regex LogicalReads();

    [GeneratedRegex(@"(?:physical|(?<!page server )read-ahead) reads (\d+)")]
    private static partial Regex PhysicalReads();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Numbers();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
