using System.Data;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using Microsoft.Data.SqlClient;

namespace MasterRad.Api.Repositories.SqlServer;

/// <summary>
/// The DDL alone would accept a product without a Deo or Sklop row, or with both. This class keeps
/// the specialization total and disjoint by always writing Proizvod and one matching row in a transaction.
/// </summary>
public class SqlProizvodRepository(SqlConnectionFactory connectionFactory) : IProizvodRepository
{
    // One row per component; a product without components still gives one row (LEFT JOIN).
    private const string SelectDetails = """
        SELECT p.Sifra, p.Naziv, p.Vrsta, d.Tezina, d.Cena,
               k.Sifra, k.Naziv, k.Vrsta, s.Kolicina
        FROM Proizvod p
        LEFT JOIN Deo d ON d.Sifra = p.Sifra
        LEFT JOIN Sastavnica s ON s.SklopSifra = p.Sifra
        LEFT JOIN Proizvod k ON k.Sifra = s.ProizvodSifra

        """;

    public async Task<IReadOnlyList<ProizvodDetails>> GetAllAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(SelectDetails + "ORDER BY p.Sifra, k.Sifra;", connection);

        return await ReadAllAsync(command, cancellationToken);
    }

    public async Task<ProizvodDetails?> GetByIdAsync(int sifra, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            SelectDetails + "WHERE p.Sifra = @Sifra ORDER BY k.Sifra;", connection);
        command.Parameters.AddValue("@Sifra", SqlDbType.Int, sifra);

        return (await ReadAllAsync(command, cancellationToken)).SingleOrDefault();
    }

    public async Task InsertAsync(Proizvod proizvod, CancellationToken cancellationToken)
    {
        const string insertProizvod = """
            INSERT INTO Proizvod (Sifra, Naziv, Vrsta) VALUES (@Sifra, @Naziv, @Vrsta);

            """;
        const string insertDeo = "INSERT INTO Deo (Sifra, Tezina, Cena) VALUES (@Sifra, @Tezina, @Cena);";
        const string insertSklop = "INSERT INTO Sklop (Sifra) VALUES (@Sifra);";

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using var command = new SqlCommand(
            insertProizvod + (IsDeo(proizvod) ? insertDeo : insertSklop), connection, transaction);
        AddParameters(command, proizvod);

        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (SqlException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException($"Proizvod '{proizvod.Sifra}' already exists.", ex);
        }
    }

    public async Task<bool> UpdateAsync(Proizvod proizvod, CancellationToken cancellationToken)
    {
        const string updateProizvod = "UPDATE Proizvod SET Naziv = @Naziv WHERE Sifra = @Sifra AND Vrsta = @Vrsta;";
        const string updateDeo = "UPDATE Deo SET Tezina = @Tezina, Cena = @Cena WHERE Sifra = @Sifra;";

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using var command = new SqlCommand(updateProizvod, connection, transaction);
        AddParameters(command, proizvod);

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            await transaction.RollbackAsync(cancellationToken);

            return await GetVrstaAsync(connection, proizvod.Sifra, cancellationToken) is null
                ? false
                : throw new ConflictException($"The type of Proizvod '{proizvod.Sifra}' cannot be changed.");
        }

        if (IsDeo(proizvod))
        {
            command.CommandText = updateDeo;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(int sifra, CancellationToken cancellationToken)
    {
        // ON DELETE CASCADE removes the Deo or Sklop row; Sastavnica has no cascade and blocks the delete.
        const string sql = "DELETE FROM Proizvod WHERE Sifra = @Sifra;";

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddValue("@Sifra", SqlDbType.Int, sifra);

        try
        {
            return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
        }
        catch (SqlException ex) when (ex.IsConstraintViolation())
        {
            throw new ConflictException($"Proizvod '{sifra}' is a component of an assembly or has components.", ex);
        }
    }

    public async Task<bool> AddStavkaAsync(Stavka stavka, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO Sastavnica (SklopSifra, ProizvodSifra, Kolicina)
            VALUES (@SklopSifra, @ProizvodSifra, @Kolicina);
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddKey(command, stavka.SklopSifra, stavka.ProizvodSifra);
        command.Parameters.AddValue("@Kolicina", SqlDbType.Int, stavka.Kolicina);

        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
            return true;
        }
        catch (SqlException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException(
                $"Proizvod '{stavka.ProizvodSifra}' is already in assembly '{stavka.SklopSifra}'.", ex);
        }
        catch (SqlException ex) when (ex.IsConstraintViolation())
        {
            return await GetVrstaAsync(connection, stavka.SklopSifra, cancellationToken) switch
            {
                null => false,
                VrstaProizvoda.Sklop =>
                    throw new ConflictException($"Proizvod '{stavka.ProizvodSifra}' does not exist.", ex),
                _ => throw new ConflictException($"Proizvod '{stavka.SklopSifra}' is not an assembly.", ex)
            };
        }
    }

    public async Task<bool> UpdateStavkaAsync(Stavka stavka, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE Sastavnica
            SET Kolicina = @Kolicina
            WHERE SklopSifra = @SklopSifra AND ProizvodSifra = @ProizvodSifra;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddKey(command, stavka.SklopSifra, stavka.ProizvodSifra);
        command.Parameters.AddValue("@Kolicina", SqlDbType.Int, stavka.Kolicina);

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<bool> DeleteStavkaAsync(int sklopSifra, int proizvodSifra, CancellationToken cancellationToken)
    {
        const string sql = "DELETE FROM Sastavnica WHERE SklopSifra = @SklopSifra AND ProizvodSifra = @ProizvodSifra;";

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddKey(command, sklopSifra, proizvodSifra);

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private static bool IsDeo(Proizvod proizvod) => proizvod.Vrsta == VrstaProizvoda.Deo;

    /// <returns>Null if the product does not exist.</returns>
    private static async Task<string?> GetVrstaAsync(
        SqlConnection connection, int sifra, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand("SELECT Vrsta FROM Proizvod WHERE Sifra = @Sifra;", connection);
        command.Parameters.AddValue("@Sifra", SqlDbType.Int, sifra);

        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    private static void AddParameters(SqlCommand command, Proizvod proizvod)
    {
        command.Parameters.AddValue("@Sifra", SqlDbType.Int, proizvod.Sifra);
        command.Parameters.AddVarChar("@Naziv", proizvod.Naziv);
        command.Parameters.AddVarChar("@Vrsta", proizvod.Vrsta);
        AddDecimal("@Tezina", proizvod.Tezina);
        AddDecimal("@Cena", proizvod.Cena);

        void AddDecimal(string name, decimal? value) =>
            command.Parameters.Add(new SqlParameter(name, SqlDbType.Decimal)
            {
                Precision = 10,
                Scale = 2,
                Value = (object?)value ?? DBNull.Value
            });
    }

    private static void AddKey(SqlCommand command, int sklopSifra, int proizvodSifra)
    {
        command.Parameters.AddValue("@SklopSifra", SqlDbType.Int, sklopSifra);
        command.Parameters.AddValue("@ProizvodSifra", SqlDbType.Int, proizvodSifra);
    }

    /// <summary>Folds the joined rows, which arrive ordered by product, into one object per product.</summary>
    private static async Task<List<ProizvodDetails>> ReadAllAsync(
        SqlCommand command, CancellationToken cancellationToken)
    {
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var proizvodi = new List<ProizvodDetails>();
        var stavke = new List<StavkaDetails>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var sifra = reader.GetInt32(0);
            if (proizvodi.Count == 0 || proizvodi[^1].Sifra != sifra)
            {
                var vrsta = reader.GetString(2);
                stavke = [];
                proizvodi.Add(new ProizvodDetails(
                    sifra,
                    reader.GetString(1),
                    vrsta,
                    reader.IsDBNull(3) ? null : reader.GetDecimal(3),
                    reader.IsDBNull(4) ? null : reader.GetDecimal(4),
                    vrsta == VrstaProizvoda.Sklop ? stavke : null));
            }

            if (!reader.IsDBNull(5))
            {
                stavke.Add(new StavkaDetails(
                    reader.GetInt32(5), reader.GetString(6), reader.GetString(7), reader.GetInt32(8)));
            }
        }

        return proizvodi;
    }
}
