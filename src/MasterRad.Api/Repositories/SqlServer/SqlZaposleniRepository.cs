using System.Data;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using Microsoft.Data.SqlClient;

namespace MasterRad.Api.Repositories.SqlServer;

public class SqlZaposleniRepository(SqlConnectionFactory connectionFactory) : IZaposleniRepository
{
    // The table is joined with itself; the supervisor is mandatory, so an INNER JOIN loses no one.
    private const string SelectDetails = """
        SELECT z.Sifra, z.Ime, z.Prezime, n.Sifra, n.Ime, n.Prezime
        FROM Zaposleni z
        INNER JOIN Zaposleni n ON n.Sifra = z.NadredjeniSifra

        """;

    public async Task<IReadOnlyList<ZaposleniDetails>> GetAllAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(SelectDetails + "ORDER BY z.Sifra;", connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var zaposleni = new List<ZaposleniDetails>();
        while (await reader.ReadAsync(cancellationToken))
        {
            zaposleni.Add(Map(reader));
        }

        return zaposleni;
    }

    public async Task<ZaposleniDetails?> GetByIdAsync(int sifra, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(SelectDetails + "WHERE z.Sifra = @Sifra;", connection);
        command.Parameters.AddValue("@Sifra", SqlDbType.Int, sifra);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        return await reader.ReadAsync(cancellationToken) ? Map(reader) : null;
    }

    public async Task InsertAsync(Zaposleni zaposleni, CancellationToken cancellationToken)
    {
        // The foreign key is checked after the row is written, so a row may refer to itself.
        const string sql = """
            INSERT INTO Zaposleni (Sifra, Ime, Prezime, NadredjeniSifra)
            VALUES (@Sifra, @Ime, @Prezime, @NadredjeniSifra);
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddParameters(command, zaposleni);

        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqlException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException($"Zaposleni '{zaposleni.Sifra}' already exists.", ex);
        }
        catch (SqlException ex) when (ex.IsConstraintViolation())
        {
            throw MissingSupervisor(zaposleni, ex);
        }
    }

    public async Task<bool> UpdateAsync(Zaposleni zaposleni, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE Zaposleni
            SET Ime = @Ime, Prezime = @Prezime, NadredjeniSifra = @NadredjeniSifra
            WHERE Sifra = @Sifra;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddParameters(command, zaposleni);

        try
        {
            return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
        }
        catch (SqlException ex) when (ex.IsConstraintViolation())
        {
            throw MissingSupervisor(zaposleni, ex);
        }
    }

    public async Task<bool> DeleteAsync(int sifra, CancellationToken cancellationToken)
    {
        const string sql = "DELETE FROM Zaposleni WHERE Sifra = @Sifra;";

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddValue("@Sifra", SqlDbType.Int, sifra);

        try
        {
            return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
        }
        catch (SqlException ex) when (ex.IsConstraintViolation())
        {
            throw new ConflictException($"Zaposleni '{sifra}' still supervises other employees.", ex);
        }
    }

    private static ConflictException MissingSupervisor(Zaposleni zaposleni, SqlException exception) =>
        new($"The supervisor '{zaposleni.NadredjeniSifra}' does not exist.", exception);

    private static void AddParameters(SqlCommand command, Zaposleni zaposleni)
    {
        command.Parameters.AddValue("@Sifra", SqlDbType.Int, zaposleni.Sifra);
        command.Parameters.AddNVarChar("@Ime", zaposleni.Ime);
        command.Parameters.AddNVarChar("@Prezime", zaposleni.Prezime);
        command.Parameters.AddValue("@NadredjeniSifra", SqlDbType.Int, zaposleni.NadredjeniSifra);
    }

    private static ZaposleniDetails Map(SqlDataReader reader) => new(
        reader.GetInt32(0),
        reader.GetString(1),
        reader.GetString(2),
        new Nadredjeni(reader.GetInt32(3), reader.GetString(4), reader.GetString(5)));
}
