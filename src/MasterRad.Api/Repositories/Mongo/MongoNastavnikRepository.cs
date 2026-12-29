using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories.Mongo.Documents;
using MongoDB.Driver;
using MongoDB.Driver.Linq;

namespace MasterRad.Api.Repositories.Mongo;

/// <summary>Every operation touches a single document, so each one is atomic without a transaction.</summary>
public class MongoNastavnikRepository(IMongoDatabase database) : INastavnikRepository
{
    private static readonly FilterDefinitionBuilder<NastavnikDocument> Filter = Builders<NastavnikDocument>.Filter;
    private static readonly UpdateDefinitionBuilder<NastavnikDocument> Update = Builders<NastavnikDocument>.Update;

    private readonly IMongoCollection<NastavnikDocument> _nastavnici =
        database.GetCollection<NastavnikDocument>(NastavnikDocument.CollectionName);

    public async Task<IReadOnlyList<NastavnikDetails>> GetAllAsync(CancellationToken cancellationToken)
    {
        var documents = await _nastavnici
            .Find(FilterDefinition<NastavnikDocument>.Empty)
            .SortBy(n => n.MaticniBroj)
            .ToListAsync(cancellationToken);

        return documents.ConvertAll(n => n.ToModel());
    }

    public async Task<NastavnikDetails?> GetByIdAsync(string maticniBroj, CancellationToken cancellationToken)
    {
        var document = await _nastavnici
            .Find(n => n.MaticniBroj == maticniBroj)
            .FirstOrDefaultAsync(cancellationToken);

        return document?.ToModel();
    }

    public async Task InsertAsync(Nastavnik nastavnik, CancellationToken cancellationToken)
    {
        var document = new NastavnikDocument
        {
            MaticniBroj = nastavnik.MaticniBroj,
            Ime = nastavnik.Ime,
            Prezime = nastavnik.Prezime
        };

        try
        {
            await _nastavnici.InsertOneAsync(document, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException($"Nastavnik '{nastavnik.MaticniBroj}' already exists.", ex);
        }
    }

    public async Task<bool> UpdateAsync(Nastavnik nastavnik, CancellationToken cancellationToken)
    {
        // Only the teacher's own fields: replacing the whole document would overwrite the embedded salaries.
        var update = Update.Combine(
            Update.SetOrUnset(n => n.Ime, nastavnik.Ime),
            Update.SetOrUnset(n => n.Prezime, nastavnik.Prezime));

        var result = await _nastavnici.UpdateOneAsync(
            n => n.MaticniBroj == nastavnik.MaticniBroj, update, cancellationToken: cancellationToken);

        return result.MatchedCount > 0;
    }

    public async Task<bool> DeleteAsync(string maticniBroj, CancellationToken cancellationToken)
    {
        var result = await _nastavnici.DeleteOneAsync(n => n.MaticniBroj == maticniBroj, cancellationToken);

        return result.DeletedCount > 0;
    }

    public async Task<bool> AddPlataAsync(Plata plata, CancellationToken cancellationToken)
    {
        // Replaces the composite primary key: the salary is added only if its number is not in the array yet.
        var result = await _nastavnici.UpdateOneAsync(
            Filter.Eq(n => n.MaticniBroj, plata.MaticniBroj)
                & Filter.Not(Filter.ElemMatch(n => n.Plate, p => p.RedniBroj == plata.RedniBroj)),
            Update.Push(n => n.Plate, PlataDocument.FromModel(plata)),
            cancellationToken: cancellationToken);

        if (result.MatchedCount > 0)
        {
            return true;
        }

        var nastavnikExists = await _nastavnici
            .Find(n => n.MaticniBroj == plata.MaticniBroj)
            .AnyAsync(cancellationToken);

        return nastavnikExists
            ? throw new ConflictException(
                $"Nastavnik '{plata.MaticniBroj}' already has salary number {plata.RedniBroj}.")
            : false;
    }

    public async Task<bool> UpdatePlataAsync(Plata plata, CancellationToken cancellationToken)
    {
        var result = await _nastavnici.UpdateOneAsync(
            Filter.Eq(n => n.MaticniBroj, plata.MaticniBroj)
                & Filter.ElemMatch(n => n.Plate, p => p.RedniBroj == plata.RedniBroj),
            Update.Set(n => n.Plate.FirstMatchingElement(), PlataDocument.FromModel(plata)),
            cancellationToken: cancellationToken);

        return result.MatchedCount > 0;
    }

    public async Task<bool> DeletePlataAsync(string maticniBroj, int redniBroj, CancellationToken cancellationToken)
    {
        var result = await _nastavnici.UpdateOneAsync(
            n => n.MaticniBroj == maticniBroj,
            Update.PullFilter(n => n.Plate, p => p.RedniBroj == redniBroj),
            cancellationToken: cancellationToken);

        return result.ModifiedCount > 0;
    }
}
