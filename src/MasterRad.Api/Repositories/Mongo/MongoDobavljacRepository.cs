using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories.Mongo.Documents;
using MongoDB.Driver;

namespace MasterRad.Api.Repositories.Mongo;

public class MongoDobavljacRepository(IMongoDatabase database) : IDobavljacRepository
{
    private readonly IMongoCollection<DobavljacDocument> _dobavljaci =
        database.GetCollection<DobavljacDocument>(DobavljacDocument.CollectionName);

    public async Task<IReadOnlyList<Dobavljac>> GetAllAsync(CancellationToken cancellationToken)
    {
        var documents = await _dobavljaci
            .Find(FilterDefinition<DobavljacDocument>.Empty)
            .SortBy(d => d.Sifra)
            .ToListAsync(cancellationToken);

        return documents.ConvertAll(d => d.ToModel());
    }

    public async Task<Dobavljac?> GetByIdAsync(int sifra, CancellationToken cancellationToken)
    {
        var document = await _dobavljaci.Find(d => d.Sifra == sifra).FirstOrDefaultAsync(cancellationToken);

        return document?.ToModel();
    }

    public async Task InsertAsync(Dobavljac dobavljac, CancellationToken cancellationToken)
    {
        try
        {
            await _dobavljaci.InsertOneAsync(
                DobavljacDocument.FromModel(dobavljac), cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException($"Dobavljac '{dobavljac.Sifra}' already exists.", ex);
        }
    }

    public async Task<bool> UpdateAsync(Dobavljac dobavljac, CancellationToken cancellationToken)
    {
        // Replacing the whole document also removes the country when a foreign supplier becomes domestic.
        var result = await _dobavljaci.ReplaceOneAsync(
            d => d.Sifra == dobavljac.Sifra,
            DobavljacDocument.FromModel(dobavljac),
            cancellationToken: cancellationToken);

        return result.MatchedCount > 0;
    }

    public async Task<bool> DeleteAsync(int sifra, CancellationToken cancellationToken)
    {
        var result = await _dobavljaci.DeleteOneAsync(d => d.Sifra == sifra, cancellationToken);

        return result.DeletedCount > 0;
    }
}
