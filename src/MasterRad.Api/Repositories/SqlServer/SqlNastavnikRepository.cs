using System.Data;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using Microsoft.Data.SqlClient;

namespace MasterRad.Api.Repositories.SqlServer;

public class SqlNastavnikRepository(SqlConnectionFactory connectionFactory) : INastavnikRepository
{
    // One row per salary; a teacher without salaries still gives one row (LEFT JOIN).
    private const string SelectDetails = """
        SELECT n.MaticniBroj, n.Ime, n.Prezime, p.RedniBroj, p.DatumIsplate, p.Iznos
        FROM Nastavnik n
        LEFT JOIN Plata p ON p.MaticniBroj = n.MaticniBroj

        """;

    public async Task<IReadOnlyList<NastavnikDetails>> GetAllAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            SelectDetails + "ORDER BY n.MaticniBroj, p.RedniBroj;", connection);

        return await ReadAllAsync(command, cancellationToken);
    }

    public async Task<NastavnikDetails?> GetByIdAsync(string maticniBroj, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            SelectDetails + "WHERE n.MaticniBroj = @MaticniBroj ORDER BY p.RedniBroj;", connection);
        command.Parameters.AddVarChar("@MaticniBroj", maticniBroj);

        return (await ReadAllAsync(command, cancellationToken)).SingleOrDefault();
    }

    public async Task InsertAsync(Nastavnik nastavnik, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO Nastavnik (MaticniBroj, Ime, Prezime)
            VALUES (@MaticniBroj, @Ime, @Prezime);
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddParameters(command, nastavnik);

        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqlException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException($"Nastavnik '{nastavnik.MaticniBroj}' already exists.", ex);
        }
    }

    public async Task<bool> UpdateAsync(Nastavnik nastavnik, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE Nastavnik
            SET Ime = @Ime, Prezime = @Prezime
            WHERE MaticniBroj = @MaticniBroj;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddParameters(command, nastavnik);

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<bool> DeleteAsync(string maticniBroj, CancellationToken cancellationToken)
    {
        // ON DELETE CASCADE removes the salaries; the returned count covers only the teacher.
        const string sql = "DELETE FROM Nastavnik WHERE MaticniBroj = @MaticniBroj;";

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddVarChar("@MaticniBroj", maticniBroj);

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<bool> AddPlataAsync(Plata plata, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO Plata (MaticniBroj, RedniBroj, DatumIsplate, Iznos)
            VALUES (@MaticniBroj, @RedniBroj, @DatumIsplate, @Iznos);
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddParameters(command, plata);

        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
            return true;
        }
        catch (SqlException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException(
                $"Nastavnik '{plata.MaticniBroj}' already has salary number {plata.RedniBroj}.", ex);
        }
        catch (SqlException ex) when (ex.IsConstraintViolation())
        {
            // The only constraint this can break is the foreign key to the teacher.
            return false;
        }
    }

    public async Task<bool> UpdatePlataAsync(Plata plata, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE Plata
            SET DatumIsplate = @DatumIsplate, Iznos = @Iznos
            WHERE MaticniBroj = @MaticniBroj AND RedniBroj = @RedniBroj;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddParameters(command, plata);

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<bool> DeletePlataAsync(string maticniBroj, int redniBroj, CancellationToken cancellationToken)
    {
        const string sql = "DELETE FROM Plata WHERE MaticniBroj = @MaticniBroj AND RedniBroj = @RedniBroj;";

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddVarChar("@MaticniBroj", maticniBroj);
        command.Parameters.AddValue("@RedniBroj", SqlDbType.Int, redniBroj);

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private static void AddParameters(SqlCommand command, Nastavnik nastavnik)
    {
        command.Parameters.AddVarChar("@MaticniBroj", nastavnik.MaticniBroj);
        command.Parameters.AddVarChar("@Ime", nastavnik.Ime);
        command.Parameters.AddVarChar("@Prezime", nastavnik.Prezime);
    }

    private static void AddParameters(SqlCommand command, Plata plata)
    {
        command.Parameters.AddVarChar("@MaticniBroj", plata.MaticniBroj);
        command.Parameters.AddValue("@RedniBroj", SqlDbType.Int, plata.RedniBroj);
        command.Parameters.AddValue("@DatumIsplate", SqlDbType.DateTime, plata.DatumIsplate);
        command.Parameters.AddValue("@Iznos", SqlDbType.Money, plata.Iznos);
    }

    /// <summary>Folds the joined rows, which arrive ordered by teacher, into one object per teacher.</summary>
    private static async Task<List<NastavnikDetails>> ReadAllAsync(
        SqlCommand command, CancellationToken cancellationToken)
    {
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var nastavnici = new List<NastavnikDetails>();
        var plate = new List<PlataDetails>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var maticniBroj = reader.GetString(0);
            if (nastavnici.Count == 0 || nastavnici[^1].MaticniBroj != maticniBroj)
            {
                plate = [];
                nastavnici.Add(new NastavnikDetails(
                    maticniBroj, reader.GetNullableString(1), reader.GetNullableString(2), plate));
            }

            if (!reader.IsDBNull(3))
            {
                plate.Add(new PlataDetails(
                    reader.GetInt32(3),
                    reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                    reader.IsDBNull(5) ? null : reader.GetDecimal(5)));
            }
        }

        return nastavnici;
    }
}
