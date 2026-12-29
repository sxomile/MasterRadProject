namespace MasterRad.Api.Testing;

/// <summary>The outcome of one measured test query.</summary>
/// <param name="Query">The statement or command that was executed.</param>
/// <param name="RowCount">All rows read, inserted, changed or deleted, not only the ones shown.</param>
/// <param name="Rows">The first rows, up to the requested number.</param>
public record TestResult<TRow>(string Query, QueryMetrics Metrics, long RowCount, IReadOnlyList<TRow> Rows);

/// <param name="ExecutionTimeMs">
/// Measured in the API, the same way for both databases: from sending the query until the last row is read.
/// </param>
/// <param name="ServerTimeMs">Time reported by the database itself, in whole milliseconds.</param>
/// <param name="LogicalReads">See LogicalReadsUnit: the two databases count different things.</param>
/// <param name="CpuTimeMs">
/// SQL Server: CPU time of the query. MongoDB: CPU time of the whole mongod process while the query ran,
/// in steps of about 16 ms; null if it cannot be read.
/// </param>
/// <param name="PhysicalReadsKb">Data read from disk, including read-ahead; 0 if everything was in memory.</param>
/// <param name="StorageSizeKb">Data and indexes of the collections or tables used by the query.</param>
/// <param name="Details">What the numbers were calculated from.</param>
public record QueryMetrics(
    double ExecutionTimeMs,
    double ServerTimeMs,
    long LogicalReads,
    string LogicalReadsUnit,
    double? CpuTimeMs,
    double PhysicalReadsKb,
    double StorageSizeKb,
    IReadOnlyList<string> Details);
