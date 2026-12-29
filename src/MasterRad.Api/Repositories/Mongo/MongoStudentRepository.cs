using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories.Mongo.Documents;
using MongoDB.Driver;

namespace MasterRad.Api.Repositories.Mongo;

public class MongoStudentRepository(IMongoDatabase database) : IStudentRepository
{
    private readonly IMongoCollection<StudentDocument> _studenti =
        database.GetCollection<StudentDocument>(StudentDocument.CollectionName);

    private readonly IMongoCollection<MestoDocument> _mesta =
        database.GetCollection<MestoDocument>(MestoDocument.CollectionName);

    public async Task<IReadOnlyList<StudentDetails>> GetAllAsync(CancellationToken cancellationToken)
    {
        var documents = await WithPlaces(_studenti.Aggregate().SortBy(s => s.Mb)).ToListAsync(cancellationToken);

        return documents.ConvertAll(s => s.ToModel());
    }

    public async Task<StudentDetails?> GetByIdAsync(string mb, CancellationToken cancellationToken)
    {
        var document = await WithPlaces(_studenti.Aggregate().Match(s => s.Mb == mb))
            .FirstOrDefaultAsync(cancellationToken);

        return document?.ToModel();
    }

    public async Task InsertAsync(Student student, CancellationToken cancellationToken)
    {
        if (!await PlacesExistAsync(student, cancellationToken))
        {
            throw MissingPlace();
        }

        try
        {
            await _studenti.InsertOneAsync(StudentDocument.FromModel(student), cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException($"Student '{student.Mb}' already exists.", ex);
        }
    }

    public async Task<bool> UpdateAsync(Student student, CancellationToken cancellationToken)
    {
        if (!await PlacesExistAsync(student, cancellationToken))
        {
            // As in SQL Server, a missing student takes precedence over a missing place.
            var studentExists = await _studenti.Find(s => s.Mb == student.Mb).AnyAsync(cancellationToken);
            return studentExists ? throw MissingPlace() : false;
        }

        var result = await _studenti.ReplaceOneAsync(
            s => s.Mb == student.Mb, StudentDocument.FromModel(student), cancellationToken: cancellationToken);

        return result.MatchedCount > 0;
    }

    public async Task<bool> DeleteAsync(string mb, CancellationToken cancellationToken)
    {
        var result = await _studenti.DeleteOneAsync(s => s.Mb == mb, cancellationToken);

        return result.DeletedCount > 0;
    }

    private IAggregateFluent<StudentWithPlaces> WithPlaces(IAggregateFluent<StudentDocument> studenti) =>
        studenti
            .Lookup<StudentDocument, MestoDocument, StudentWithPlaces>(
                _mesta, s => s.PttPrebivaliste, m => m.PttBroj, r => r.Prebivaliste)
            .Lookup<StudentWithPlaces, MestoDocument, StudentWithPlaces>(
                _mesta, s => s.PttRodnoMesto!, m => m.PttBroj, r => r.RodnoMesto);

    /// <summary>Replaces the two foreign keys to Mesto, using a single query for both places.</summary>
    private async Task<bool> PlacesExistAsync(Student student, CancellationToken cancellationToken)
    {
        var keys = new HashSet<string> { student.PttBrojPrebivaliste };
        if (student.PttBrojRodnoMesto is not null)
        {
            keys.Add(student.PttBrojRodnoMesto);
        }

        var found = await _mesta.CountDocumentsAsync(
            Builders<MestoDocument>.Filter.In(m => m.PttBroj, keys), cancellationToken: cancellationToken);

        return found == keys.Count;
    }

    private static ConflictException MissingPlace() =>
        new("The place of residence or birthplace does not exist.");
}
