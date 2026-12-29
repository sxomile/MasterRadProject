using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using Microsoft.Data.SqlClient;

namespace MasterRad.Api.Repositories.SqlServer;

public class SqlMestoRepository(SqlConnectionFactory connectionFactory) : IMestoRepository
{
    public async Task<IReadOnlyList<Mesto>> GetAllAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT PTTBroj, Naziv, Skracenica
            FROM Mesto
            ORDER BY PTTBroj;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var mesta = new List<Mesto>();
        while (await reader.ReadAsync(cancellationToken))
        {
            mesta.Add(Map(reader));
        }

        return mesta;
    }

    public async Task<Mesto?> GetByIdAsync(string pttBroj, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT PTTBroj, Naziv, Skracenica
            FROM Mesto
            WHERE PTTBroj = @PttBroj;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddVarChar("@PttBroj", pttBroj);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        return await reader.ReadAsync(cancellationToken) ? Map(reader) : null;
    }

    public async Task InsertAsync(Mesto mesto, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO Mesto (PTTBroj, Naziv, Skracenica)
            VALUES (@PttBroj, @Naziv, @Skracenica);
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddParameters(command, mesto);

        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqlException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException($"Mesto '{mesto.PttBroj}' already exists.", ex);
        }
    }

    public async Task<bool> UpdateAsync(Mesto mesto, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE Mesto
            SET Naziv = @Naziv, Skracenica = @Skracenica
            WHERE PTTBroj = @PttBroj;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddParameters(command, mesto);

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<bool> DeleteAsync(string pttBroj, CancellationToken cancellationToken)
    {
        const string sql = "DELETE FROM Mesto WHERE PTTBroj = @PttBroj;";

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddVarChar("@PttBroj", pttBroj);

        try
        {
            return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
        }
        catch (SqlException ex) when (ex.IsConstraintViolation())
        {
            throw new ConflictException($"Mesto '{pttBroj}' is still in use.", ex);
        }
    }

    public async Task<long> DeleteRangeAsync(
        string pocetniPttBroj, string krajnjiPttBroj, CancellationToken cancellationToken)
    {
        const string sql = "DELETE FROM Mesto WHERE PTTBroj BETWEEN @PocetniPttBroj AND @KrajnjiPttBroj;";

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);

        // No time limit: checking the foreign keys scans all students, because those columns have no index.
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 0 };
        command.Parameters.AddVarChar("@PocetniPttBroj", pocetniPttBroj);
        command.Parameters.AddVarChar("@KrajnjiPttBroj", krajnjiPttBroj);

        try
        {
            return await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqlException ex) when (ex.IsConstraintViolation())
        {
            throw new ConflictException(
                $"A mesto from '{pocetniPttBroj}' to '{krajnjiPttBroj}' is still in use. Nothing was deleted.", ex);
        }
    }

    private static void AddParameters(SqlCommand command, Mesto mesto)
    {
        command.Parameters.AddVarChar("@PttBroj", mesto.PttBroj);
        command.Parameters.AddVarChar("@Naziv", mesto.Naziv);
        command.Parameters.AddVarChar("@Skracenica", mesto.Skracenica);
    }

    private static Mesto Map(SqlDataReader reader) =>
        new(reader.GetString(0), reader.GetString(1), reader.GetString(2));
}
