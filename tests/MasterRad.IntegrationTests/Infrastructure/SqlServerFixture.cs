using Microsoft.Data.SqlClient;

namespace MasterRad.IntegrationTests.Infrastructure;

public class SqlServerFixture : DatabaseFixture
{
    protected override string RouteSegment => "sql";

    protected override async Task RecreateDatabaseAsync()
    {
        await ExecuteAsync("master", $"""
            IF DB_ID(N'{TestDatabase}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{TestDatabase}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{TestDatabase}];
            END
            CREATE DATABASE [{TestDatabase}] COLLATE Latin1_General_100_CI_AS_SC_UTF8;
            """);

        // The schema comes from the original DDL scripts, so the tests always match them.
        var scripts = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Ddl"), "Slucaj*.sql");
        foreach (var script in scripts.Order(StringComparer.Ordinal))
        {
            await ExecuteAsync(TestDatabase, await File.ReadAllTextAsync(script));
        }
    }

    // Child tables first, because of the foreign keys.
    public override Task ClearAsync() => ExecuteAsync(TestDatabase, """
        DELETE FROM Sastavnica; DELETE FROM Sklop; DELETE FROM Deo; DELETE FROM Proizvod;
        DELETE FROM Zaposleni;
        DELETE FROM Dobavljac;
        DELETE FROM Plata; DELETE FROM Nastavnik;
        DELETE FROM Sediste; DELETE FROM Datum; DELETE FROM Proizvodjac;
        DELETE FROM Student; DELETE FROM Mesto;
        """);

    public async Task<object?> ScalarAsync(string sql)
    {
        await using var connection = new SqlConnection($"{SqlServer};Database={TestDatabase}");
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        return await command.ExecuteScalarAsync();
    }

    private static async Task ExecuteAsync(string database, string sql)
    {
        await using var connection = new SqlConnection($"{SqlServer};Database={database}");
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
