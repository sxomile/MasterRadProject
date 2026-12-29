using System.Data;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using Microsoft.Data.SqlClient;

namespace MasterRad.Api.Repositories.SqlServer;

public class SqlProizvodjacRepository(SqlConnectionFactory connectionFactory) : IProizvodjacRepository
{
    // One row per seat; a manufacturer without seats still gives one row (LEFT JOIN).
    private const string SelectDetails = """
        SELECT p.ProizvodjacId, p.Naziv, p.SkraceniNaziv, p.Telefon, p.Email,
               p.WebSajt, p.GodinaOsnivanja, p.Delatnost, p.StatusAktivan,
               s.Od, m.PTTBroj, m.Naziv, m.Skracenica
        FROM Proizvodjac p
        LEFT JOIN Sediste s ON s.ProizvodjacId = p.ProizvodjacId
        LEFT JOIN Mesto m ON m.PTTBroj = s.PttBroj

        """;

    public async Task<IReadOnlyList<ProizvodjacDetails>> GetAllAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            SelectDetails + "ORDER BY p.ProizvodjacId, s.Od, s.PttBroj;", connection);

        return await ReadAllAsync(command, cancellationToken);
    }

    public async Task<ProizvodjacDetails?> GetByIdAsync(int proizvodjacId, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            SelectDetails + "WHERE p.ProizvodjacId = @ProizvodjacId ORDER BY s.Od, s.PttBroj;", connection);
        command.Parameters.AddValue("@ProizvodjacId", SqlDbType.Int, proizvodjacId);

        return (await ReadAllAsync(command, cancellationToken)).SingleOrDefault();
    }

    public async Task<int> InsertAsync(Proizvodjac proizvodjac, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO Proizvodjac
                (Naziv, SkraceniNaziv, Telefon, Email, WebSajt, GodinaOsnivanja, Delatnost, StatusAktivan)
            OUTPUT INSERTED.ProizvodjacId
            VALUES
                (@Naziv, @SkraceniNaziv, @Telefon, @Email, @WebSajt, @GodinaOsnivanja, @Delatnost, @StatusAktivan);
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddAttributes(command, proizvodjac);

        return (int)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    public async Task<bool> UpdateAsync(Proizvodjac proizvodjac, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE Proizvodjac
            SET Naziv = @Naziv,
                SkraceniNaziv = @SkraceniNaziv,
                Telefon = @Telefon,
                Email = @Email,
                WebSajt = @WebSajt,
                GodinaOsnivanja = @GodinaOsnivanja,
                Delatnost = @Delatnost,
                StatusAktivan = @StatusAktivan
            WHERE ProizvodjacId = @ProizvodjacId;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddValue("@ProizvodjacId", SqlDbType.Int, proizvodjac.ProizvodjacId);
        AddAttributes(command, proizvodjac);

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<bool> DeleteAsync(int proizvodjacId, CancellationToken cancellationToken)
    {
        const string sql = "DELETE FROM Proizvodjac WHERE ProizvodjacId = @ProizvodjacId;";

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddValue("@ProizvodjacId", SqlDbType.Int, proizvodjacId);

        try
        {
            return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
        }
        catch (SqlException ex) when (ex.IsConstraintViolation())
        {
            throw new ConflictException($"Proizvodjac '{proizvodjacId}' still has seats.", ex);
        }
    }

    public async Task<bool> AddSedisteAsync(Sediste sediste, CancellationToken cancellationToken)
    {
        // The locks keep two requests from both finding the date missing and then inserting it twice.
        const string sql = """
            INSERT INTO Datum (Od)
            SELECT @Od
            WHERE NOT EXISTS (SELECT 1 FROM Datum WITH (UPDLOCK, HOLDLOCK) WHERE Od = @Od);

            INSERT INTO Sediste (ProizvodjacId, PttBroj, Od)
            VALUES (@ProizvodjacId, @PttBroj, @Od);
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection, transaction);
        AddKey(command, sediste);

        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (SqlException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException("The manufacturer already has this seat from the same date.", ex);
        }
        catch (SqlException ex) when (ex.IsConstraintViolation())
        {
            // Roll back first, so that a date added for this seat does not stay behind.
            await transaction.RollbackAsync(cancellationToken);

            // The DDL leaves the foreign keys unnamed, so the error does not reliably say which one failed.
            return await ExistsAsync(connection, sediste.ProizvodjacId, cancellationToken)
                ? throw new ConflictException($"Mesto '{sediste.PttBroj}' does not exist.", ex)
                : false;
        }
    }

    public async Task<bool> DeleteSedisteAsync(Sediste sediste, CancellationToken cancellationToken)
    {
        const string sql = """
            DELETE FROM Sediste
            WHERE ProizvodjacId = @ProizvodjacId AND PttBroj = @PttBroj AND Od = @Od;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddKey(command, sediste);

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private static async Task<bool> ExistsAsync(
        SqlConnection connection, int proizvodjacId, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(
            "SELECT 1 FROM Proizvodjac WHERE ProizvodjacId = @ProizvodjacId;", connection);
        command.Parameters.AddValue("@ProizvodjacId", SqlDbType.Int, proizvodjacId);

        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    private static void AddAttributes(SqlCommand command, Proizvodjac proizvodjac)
    {
        command.Parameters.AddVarChar("@Naziv", proizvodjac.Naziv);
        command.Parameters.AddVarChar("@SkraceniNaziv", proizvodjac.SkraceniNaziv);
        command.Parameters.AddVarChar("@Telefon", proizvodjac.Telefon);
        command.Parameters.AddVarChar("@Email", proizvodjac.Email);
        command.Parameters.AddVarChar("@WebSajt", proizvodjac.WebSajt);
        command.Parameters.AddValue("@GodinaOsnivanja", SqlDbType.Int, proizvodjac.GodinaOsnivanja);
        command.Parameters.AddVarChar("@Delatnost", proizvodjac.Delatnost);
        command.Parameters.AddValue("@StatusAktivan", SqlDbType.Bit, proizvodjac.StatusAktivan);
    }

    private static void AddKey(SqlCommand command, Sediste sediste)
    {
        command.Parameters.AddValue("@ProizvodjacId", SqlDbType.Int, sediste.ProizvodjacId);
        command.Parameters.AddVarChar("@PttBroj", sediste.PttBroj);
        command.Parameters.AddValue("@Od", SqlDbType.Date, sediste.Od);
    }

    /// <summary>Folds the joined rows, which arrive ordered by manufacturer, into one object per manufacturer.</summary>
    private static async Task<List<ProizvodjacDetails>> ReadAllAsync(
        SqlCommand command, CancellationToken cancellationToken)
    {
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var proizvodjaci = new List<ProizvodjacDetails>();
        var sedista = new List<SedisteDetails>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var proizvodjacId = reader.GetInt32(0);
            if (proizvodjaci.Count == 0 || proizvodjaci[^1].ProizvodjacId != proizvodjacId)
            {
                sedista = [];
                proizvodjaci.Add(new ProizvodjacDetails(
                    proizvodjacId,
                    reader.GetString(1),
                    reader.GetNullableString(2),
                    reader.GetNullableString(3),
                    reader.GetNullableString(4),
                    reader.GetNullableString(5),
                    reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    reader.GetNullableString(7),
                    reader.IsDBNull(8) ? null : reader.GetBoolean(8),
                    sedista));
            }

            if (!reader.IsDBNull(9))
            {
                sedista.Add(new SedisteDetails(
                    new Mesto(reader.GetString(10), reader.GetString(11), reader.GetString(12)),
                    reader.GetFieldValue<DateOnly>(9)));
            }
        }

        return proizvodjaci;
    }
}
