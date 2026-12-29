using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories.Mongo.Documents;
using MongoDB.Driver;

namespace MasterRad.Api.Repositories.Mongo;

public class MongoMestoRepository(IMongoDatabase database) : IMestoRepository
{
    private readonly IMongoCollection<MestoDocument> _mesta =
        database.GetCollection<MestoDocument>(MestoDocument.CollectionName);

    private readonly IMongoCollection<StudentDocument> _studenti =
        database.GetCollection<StudentDocument>(StudentDocument.CollectionName);

    private readonly IMongoCollection<ProizvodjacDocument> _proizvodjaci =
        database.GetCollection<ProizvodjacDocument>(ProizvodjacDocument.CollectionName);

    public async Task<IReadOnlyList<Mesto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var documents = await _mesta
            .Find(FilterDefinition<MestoDocument>.Empty)
            .SortBy(m => m.PttBroj)
            .ToListAsync(cancellationToken);

        return documents.ConvertAll(m => m.ToModel());
    }

    public async Task<Mesto?> GetByIdAsync(string pttBroj, CancellationToken cancellationToken)
    {
        var document = await _mesta.Find(m => m.PttBroj == pttBroj).FirstOrDefaultAsync(cancellationToken);

        return document?.ToModel();
    }

    public async Task InsertAsync(Mesto mesto, CancellationToken cancellationToken)
    {
        try
        {
            await _mesta.InsertOneAsync(MestoDocument.FromModel(mesto), cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException($"Mesto '{mesto.PttBroj}' already exists.", ex);
        }
    }

    public async Task<bool> UpdateAsync(Mesto mesto, CancellationToken cancellationToken)
    {
        var result = await _mesta.ReplaceOneAsync(
            m => m.PttBroj == mesto.PttBroj, MestoDocument.FromModel(mesto), cancellationToken: cancellationToken);

        return result.MatchedCount > 0;
    }

    public async Task<bool> DeleteAsync(string pttBroj, CancellationToken cancellationToken)
    {
        // MongoDB has no foreign keys, so references are checked here. Unlike in SQL Server, a student
        // or seat written between this check and the delete would be left pointing to a missing place.
        var inUse =
            await _studenti
                .Find(s => s.PttPrebivaliste == pttBroj || s.PttRodnoMesto == pttBroj)
                .AnyAsync(cancellationToken)
            || await _proizvodjaci
                .Find(p => p.Sedista.Any(s => s.PttBroj == pttBroj))
                .AnyAsync(cancellationToken);

        if (inUse)
        {
            throw new ConflictException($"Mesto '{pttBroj}' is still in use.");
        }

        var result = await _mesta.DeleteOneAsync(m => m.PttBroj == pttBroj, cancellationToken);

        return result.DeletedCount > 0;
    }
}
