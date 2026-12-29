using System.Data;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using Microsoft.Data.SqlClient;

namespace MasterRad.Api.Repositories.SqlServer;

public class SqlDobavljacRepository(SqlConnectionFactory connectionFactory) : IDobavljacRepository
{
    public async Task<IReadOnlyList<Dobavljac>> GetAllAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT Sifra, Naziv, Adresa, Vrsta, Mesto, Tip, Drzava
            FROM Dobavljac
            ORDER BY Sifra;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var dobavljaci = new List<Dobavljac>();
        while (await reader.ReadAsync(cancellationToken))
        {
            dobavljaci.Add(Map(reader));
        }

        return dobavljaci;
    }

    public async Task<Dobavljac?> GetByIdAsync(int sifra, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT Sifra, Naziv, Adresa, Vrsta, Mesto, Tip, Drzava
            FROM Dobavljac
            WHERE Sifra = @Sifra;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddValue("@Sifra", SqlDbType.Int, sifra);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        return await reader.ReadAsync(cancellationToken) ? Map(reader) : null;
    }

    public async Task InsertAsync(Dobavljac dobavljac, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO Dobavljac (Sifra, Naziv, Adresa, Vrsta, Mesto, Tip, Drzava)
            VALUES (@Sifra, @Naziv, @Adresa, @Vrsta, @Mesto, @Tip, @Drzava);
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddParameters(command, dobavljac);

        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqlException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException($"Dobavljac '{dobavljac.Sifra}' already exists.", ex);
        }
    }

    public async Task<bool> UpdateAsync(Dobavljac dobavljac, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE Dobavljac
            SET Naziv = @Naziv,
                Adresa = @Adresa,
                Vrsta = @Vrsta,
                Mesto = @Mesto,
                Tip = @Tip,
                Drzava = @Drzava
            WHERE Sifra = @Sifra;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddParameters(command, dobavljac);

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<bool> DeleteAsync(int sifra, CancellationToken cancellationToken)
    {
        const string sql = "DELETE FROM Dobavljac WHERE Sifra = @Sifra;";

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddValue("@Sifra", SqlDbType.Int, sifra);

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private static void AddParameters(SqlCommand command, Dobavljac dobavljac)
    {
        command.Parameters.AddValue("@Sifra", SqlDbType.Int, dobavljac.Sifra);
        command.Parameters.AddVarChar("@Naziv", dobavljac.Naziv);
        command.Parameters.AddVarChar("@Adresa", dobavljac.Adresa);
        command.Parameters.AddVarChar("@Vrsta", dobavljac.Vrsta);
        command.Parameters.AddVarChar("@Mesto", dobavljac.Mesto);
        command.Parameters.AddVarChar("@Tip", dobavljac.Tip);
        command.Parameters.AddVarChar("@Drzava", dobavljac.Drzava);
    }

    private static Dobavljac Map(SqlDataReader reader) => new(
        reader.GetInt32(0),
        reader.GetString(1),
        reader.GetNullableString(2),
        reader.GetNullableString(3),
        reader.GetNullableString(4),
        reader.GetString(5),
        reader.GetNullableString(6));
}
