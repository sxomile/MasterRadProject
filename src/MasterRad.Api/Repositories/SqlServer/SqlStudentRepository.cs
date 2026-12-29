using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using Microsoft.Data.SqlClient;

namespace MasterRad.Api.Repositories.SqlServer;

public class SqlStudentRepository(SqlConnectionFactory connectionFactory) : IStudentRepository
{
    // The residence is mandatory (INNER JOIN), the birthplace is optional (LEFT JOIN).
    private const string SelectDetails = """
        SELECT s.MB, s.BrojIndeksa, s.Ime, s.Prezime, s.Adresa,
               p.PTTBroj, p.Naziv, p.Skracenica,
               r.PTTBroj, r.Naziv, r.Skracenica
        FROM Student s
        INNER JOIN Mesto p ON p.PTTBroj = s.PTTBrojPrebivaliste
        LEFT JOIN Mesto r ON r.PTTBroj = s.PTTBrojRodnoMesto

        """;

    public async Task<IReadOnlyList<StudentDetails>> GetAllAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(SelectDetails + "ORDER BY s.MB;", connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var studenti = new List<StudentDetails>();
        while (await reader.ReadAsync(cancellationToken))
        {
            studenti.Add(Map(reader));
        }

        return studenti;
    }

    public async Task<StudentDetails?> GetByIdAsync(string mb, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(SelectDetails + "WHERE s.MB = @Mb;", connection);
        command.Parameters.AddVarChar("@Mb", mb);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        return await reader.ReadAsync(cancellationToken) ? Map(reader) : null;
    }

    public async Task InsertAsync(Student student, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO Student (MB, BrojIndeksa, Ime, Prezime, Adresa, PTTBrojPrebivaliste, PTTBrojRodnoMesto)
            VALUES (@Mb, @BrojIndeksa, @Ime, @Prezime, @Adresa, @PttBrojPrebivaliste, @PttBrojRodnoMesto);
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddParameters(command, student);

        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqlException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException($"Student '{student.Mb}' already exists.", ex);
        }
        catch (SqlException ex) when (ex.IsConstraintViolation())
        {
            throw MissingPlace(ex);
        }
    }

    public async Task<bool> UpdateAsync(Student student, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE Student
            SET BrojIndeksa = @BrojIndeksa,
                Ime = @Ime,
                Prezime = @Prezime,
                Adresa = @Adresa,
                PTTBrojPrebivaliste = @PttBrojPrebivaliste,
                PTTBrojRodnoMesto = @PttBrojRodnoMesto
            WHERE MB = @Mb;
            """;

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddParameters(command, student);

        try
        {
            return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
        }
        catch (SqlException ex) when (ex.IsConstraintViolation())
        {
            throw MissingPlace(ex);
        }
    }

    public async Task<bool> DeleteAsync(string mb, CancellationToken cancellationToken)
    {
        const string sql = "DELETE FROM Student WHERE MB = @Mb;";

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddVarChar("@Mb", mb);

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private static ConflictException MissingPlace(SqlException exception) =>
        new("The place of residence or birthplace does not exist.", exception);

    private static void AddParameters(SqlCommand command, Student student)
    {
        command.Parameters.AddVarChar("@Mb", student.Mb);
        command.Parameters.AddVarChar("@BrojIndeksa", student.BrojIndeksa);
        command.Parameters.AddVarChar("@Ime", student.Ime);
        command.Parameters.AddVarChar("@Prezime", student.Prezime);
        command.Parameters.AddVarChar("@Adresa", student.Adresa);
        command.Parameters.AddVarChar("@PttBrojPrebivaliste", student.PttBrojPrebivaliste);
        command.Parameters.AddVarChar("@PttBrojRodnoMesto", student.PttBrojRodnoMesto);
    }

    private static StudentDetails Map(SqlDataReader reader) => new(
        reader.GetString(0),
        reader.GetString(1),
        reader.GetString(2),
        reader.GetString(3),
        reader.GetString(4),
        new Mesto(reader.GetString(5), reader.GetString(6), reader.GetString(7)),
        reader.IsDBNull(8) ? null : new Mesto(reader.GetString(8), reader.GetString(9), reader.GetString(10)));
}
