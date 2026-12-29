using System.Data;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Testing;
using Microsoft.Data.SqlClient;

namespace MasterRad.Api.Repositories.SqlServer;

public class SqlSlucaj1TestRepository(SqlConnectionFactory connectionFactory) : ISlucaj1TestRepository
{
    private const int BatchSize = 50_000;

    // LIKE patterns with the same meaning as the regular expressions in Slucaj1Generator.
    private const string Digit = "[0-9]";
    private const string FourDigits = Digit + Digit + Digit + Digit;
    private const string GeneratedMb = "'9" + FourDigits + FourDigits + FourDigits + "'";
    private const string GeneratedPtt = "'GEN" + FourDigits + Digit + Digit + Digit + "'";

    private static readonly string[] StudentTable = ["Student"];
    private static readonly string[] StudentAndMestoTables = ["Student", "Mesto"];

    public async Task InsertGeneratedAsync(
        IEnumerable<Mesto> mesta, IEnumerable<Student> studenti, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);

        await BulkCopyAsync(
            connection, "Mesto", ["PTTBroj", "Naziv", "Skracenica"],
            mesta.Select(m => new object?[] { m.PttBroj, m.Naziv, m.Skracenica }), cancellationToken);
        await BulkCopyStudentiAsync(connection, "Student", studenti, cancellationToken);
    }

    public async Task<(long Studenti, long Mesta)> DeleteGeneratedAsync(CancellationToken cancellationToken)
    {
        const string isUsedElsewhere = $"""
            SELECT CASE WHEN
                EXISTS (SELECT 1 FROM Student WHERE MB NOT LIKE {GeneratedMb}
                        AND (PTTBrojPrebivaliste LIKE {GeneratedPtt} OR PTTBrojRodnoMesto LIKE {GeneratedPtt}))
                OR EXISTS (SELECT 1 FROM Sediste WHERE PttBroj LIKE {GeneratedPtt})
            THEN 1 ELSE 0 END;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);

        await using (var command = CreateCommand(connection, isUsedElsewhere))
        {
            if ((int)(await command.ExecuteScalarAsync(cancellationToken))! == 1)
            {
                throw new ConflictException(
                    "A student or a seat that was not generated refers to a generated place. Change it first.");
            }
        }

        var studenti = await DeleteInBatchesAsync(connection, $"Student WHERE MB LIKE {GeneratedMb}", cancellationToken);
        var mesta = await DeleteInBatchesAsync(connection, $"Mesto WHERE PTTBroj LIKE {GeneratedPtt}", cancellationToken);

        // Otherwise half-empty pages would distort the storage size and the reads of later tests.
        await using var rebuild = CreateCommand(
            connection, "ALTER INDEX ALL ON Student REBUILD; ALTER INDEX ALL ON Mesto REBUILD;");
        await rebuild.ExecuteNonQueryAsync(cancellationToken);

        return (studenti, mesta);
    }

    public async Task<int> CountGeneratedMestaAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = CreateCommand(
            connection, $"SELECT COUNT(*) FROM Mesto WHERE PTTBroj LIKE {GeneratedPtt};");

        return (int)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    public async Task<string?> GetLastGeneratedMbAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = CreateCommand(
            connection, $"SELECT TOP (1) MB FROM Student WHERE MB LIKE {GeneratedMb} ORDER BY MB DESC;");

        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    public async Task<TestResult<Student>> FindByMbAsync(
        string mb, int maxRows, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT *
            FROM Student
            WHERE MB = @MB;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = CreateCommand(connection, sql);
        command.Parameters.AddVarChar("@MB", mb);

        return await MeasureReadAsync(command, MapStudent, StudentTable, maxRows, cancellationToken);
    }

    public async Task<TestResult<Student>> FindByPrebivalisteAsync(
        string pttBroj, int maxRows, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT *
            FROM Student
            WHERE PTTBrojPrebivaliste = @PTTBroj;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = CreateCommand(connection, sql);
        command.Parameters.AddVarChar("@PTTBroj", pttBroj);

        return await MeasureReadAsync(command, MapStudent, StudentTable, maxRows, cancellationToken);
    }

    public async Task<TestResult<StudentSaMestima>> GetWithPlacesAsync(
        int maxRows, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                s.MB,
                s.Ime,
                s.Prezime,
                mp.Naziv AS MestoPrebivalista,
                mr.Naziv AS MestoRodjenja
            FROM Student s
            INNER JOIN Mesto mp
                ON s.PTTBrojPrebivaliste = mp.PTTBroj
            LEFT JOIN Mesto mr
                ON s.PTTBrojRodnoMesto = mr.PTTBroj;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = CreateCommand(connection, sql);

        return await MeasureReadAsync(
            command,
            reader => new StudentSaMestima(
                reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetNullableString(4)),
            StudentAndMestoTables, maxRows, cancellationToken);
    }

    public async Task<TestResult<Student>> InsertBatchAsync(
        IReadOnlyList<Student> studenti, int maxRows, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO Student
                (MB, BrojIndeksa, Ime, Prezime, Adresa,
                 PTTBrojPrebivaliste, PTTBrojRodnoMesto)
            SELECT
                MB, BrojIndeksa, Ime, Prezime, Adresa,
                PTTBrojPrebivaliste, PTTBrojRodnoMesto
            FROM #StudentZaUnos;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);

        // A temporary table with the columns of Student; it disappears when the connection is closed.
        await using (var create = CreateCommand(connection, "SELECT TOP (0) * INTO #StudentZaUnos FROM Student;"))
        {
            await create.ExecuteNonQueryAsync(cancellationToken);
        }

        await BulkCopyStudentiAsync(connection, "#StudentZaUnos", studenti, cancellationToken);

        await using var command = CreateCommand(connection, sql);
        return await MeasureWriteAsync(command, studenti.Take(maxRows).ToList(), cancellationToken);
    }

    public async Task<TestResult<Student>> UpdateBatchAsync(
        string pocetniMb, string krajnjiMb, string noviPttBroj, int maxRows, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE Student
            SET PTTBrojPrebivaliste = @NoviPTTBroj
            WHERE MB BETWEEN @PocetniMB AND @KrajnjiMB;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = CreateCommand(connection, sql);
        command.Parameters.AddVarChar("@NoviPTTBroj", noviPttBroj);
        AddRange(command, pocetniMb, krajnjiMb);
        var result = await MeasureWriteAsync(command, [], cancellationToken);

        // The changed rows are read only to be shown, after the measurement.
        await using var select = CreateCommand(
            connection, "SELECT TOP (@MaxRows) * FROM Student WHERE MB BETWEEN @PocetniMB AND @KrajnjiMB ORDER BY MB;");
        select.Parameters.AddValue("@MaxRows", SqlDbType.Int, maxRows);
        AddRange(select, pocetniMb, krajnjiMb);

        return result with { Rows = (await ReadAsync(select, MapStudent, maxRows, cancellationToken)).Rows };
    }

    public async Task<TestResult<Student>> DeleteBatchAsync(
        string pocetniMb, string krajnjiMb, CancellationToken cancellationToken)
    {
        const string sql = """
            DELETE FROM Student
            WHERE MB BETWEEN @PocetniMB AND @KrajnjiMB;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = CreateCommand(connection, sql);
        AddRange(command, pocetniMb, krajnjiMb);

        return await MeasureWriteAsync(command, [], cancellationToken);
    }

    private static async Task<TestResult<TRow>> MeasureReadAsync<TRow>(
        SqlCommand command, Func<SqlDataReader, TRow> map, string[] tables, int maxRows,
        CancellationToken cancellationToken)
    {
        var (result, metrics) = await SqlQueryMeter.MeasureAsync(
            command.Connection, () => ReadAsync(command, map, maxRows, cancellationToken), tables, cancellationToken);

        return new TestResult<TRow>(command.CommandText, metrics, result.Count, result.Rows);
    }

    private static async Task<TestResult<Student>> MeasureWriteAsync(
        SqlCommand command, IReadOnlyList<Student> rows, CancellationToken cancellationToken)
    {
        var (count, metrics) = await SqlQueryMeter.MeasureAsync(
            command.Connection, () => command.ExecuteNonQueryAsync(cancellationToken), StudentTable, cancellationToken);

        return new TestResult<Student>(command.CommandText, metrics, count, rows);
    }

    /// <summary>Reads and maps every row, but keeps only the first ones.</summary>
    private static async Task<(long Count, List<TRow> Rows)> ReadAsync<TRow>(
        SqlCommand command, Func<SqlDataReader, TRow> map, int maxRows, CancellationToken cancellationToken)
    {
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        long count = 0;
        var rows = new List<TRow>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var row = map(reader);
            if (count++ < maxRows)
            {
                rows.Add(row);
            }
        }

        // The statistics are sent after the rows, so the rest of the response has to be read as well.
        while (await reader.NextResultAsync(cancellationToken))
        {
        }

        return (count, rows);
    }

    private static async Task<long> DeleteInBatchesAsync(
        SqlConnection connection, string fromAndWhere, CancellationToken cancellationToken)
    {
        // Small transactions keep the log file from growing with the size of the data.
        await using var command = CreateCommand(connection, $"DELETE TOP ({BatchSize}) FROM {fromAndWhere};");

        long total = 0;
        int deleted;
        do
        {
            deleted = await command.ExecuteNonQueryAsync(cancellationToken);
            total += deleted;
        }
        while (deleted == BatchSize);

        return total;
    }

    private static Task BulkCopyStudentiAsync(
        SqlConnection connection, string table, IEnumerable<Student> studenti, CancellationToken cancellationToken) =>
        BulkCopyAsync(
            connection, table,
            ["MB", "BrojIndeksa", "Ime", "Prezime", "Adresa", "PTTBrojPrebivaliste", "PTTBrojRodnoMesto"],
            studenti.Select(s => new object?[]
            {
                s.Mb, s.BrojIndeksa, s.Ime, s.Prezime, s.Adresa, s.PttBrojPrebivaliste, s.PttBrojRodnoMesto
            }),
            cancellationToken);

    private static async Task BulkCopyAsync(
        SqlConnection connection, string table, string[] columns, IEnumerable<object?[]> rows,
        CancellationToken cancellationToken)
    {
        // Without CheckConstraints, SQL Server would skip the foreign keys and stop trusting them,
        // which would also change the plans of later queries.
        using var bulkCopy = new SqlBulkCopy(
            connection, SqlBulkCopyOptions.CheckConstraints | SqlBulkCopyOptions.TableLock, null)
        {
            DestinationTableName = table,
            BulkCopyTimeout = 0
        };

        using var data = new DataTable();
        foreach (var column in columns)
        {
            data.Columns.Add(column, typeof(string));
            bulkCopy.ColumnMappings.Add(column, column);
        }

        foreach (var batch in rows.Chunk(BatchSize))
        {
            data.Clear();
            foreach (var row in batch)
            {
                data.Rows.Add(row);
            }

            await bulkCopy.WriteToServerAsync(data, cancellationToken);
        }
    }

    /// <summary>Without a time limit, because queries over millions of rows may take longer than the default 30 s.</summary>
    private static SqlCommand CreateCommand(SqlConnection connection, string sql) =>
        new(sql, connection) { CommandTimeout = 0 };

    private static void AddRange(SqlCommand command, string pocetniMb, string krajnjiMb)
    {
        command.Parameters.AddVarChar("@PocetniMB", pocetniMb);
        command.Parameters.AddVarChar("@KrajnjiMB", krajnjiMb);
    }

    private static Student MapStudent(SqlDataReader reader) => new(
        reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
        reader.GetString(4), reader.GetString(5), reader.GetNullableString(6));
}
