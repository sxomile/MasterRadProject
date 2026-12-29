using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories.Mongo.Documents;
using MongoDB.Driver;

namespace MasterRad.Api.Repositories.Mongo;

public class MongoZaposleniRepository(IMongoDatabase database) : IZaposleniRepository
{
    private readonly IMongoCollection<ZaposleniDocument> _zaposleni =
        database.GetCollection<ZaposleniDocument>(ZaposleniDocument.CollectionName);

    public async Task<IReadOnlyList<ZaposleniDetails>> GetAllAsync(CancellationToken cancellationToken)
    {
        var documents = await WithSupervisor(_zaposleni.Aggregate().SortBy(z => z.Sifra))
            .ToListAsync(cancellationToken);

        return documents.ConvertAll(z => z.ToModel());
    }

    public async Task<ZaposleniDetails?> GetByIdAsync(int sifra, CancellationToken cancellationToken)
    {
        var document = await WithSupervisor(_zaposleni.Aggregate().Match(z => z.Sifra == sifra))
            .FirstOrDefaultAsync(cancellationToken);

        return document?.ToModel();
    }

    public async Task InsertAsync(Zaposleni zaposleni, CancellationToken cancellationToken)
    {
        if (!await SupervisorExistsAsync(zaposleni, cancellationToken))
        {
            throw MissingSupervisor(zaposleni);
        }

        try
        {
            await _zaposleni.InsertOneAsync(
                ZaposleniDocument.FromModel(zaposleni), cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException($"Zaposleni '{zaposleni.Sifra}' already exists.", ex);
        }
    }

    public async Task<bool> UpdateAsync(Zaposleni zaposleni, CancellationToken cancellationToken)
    {
        if (!await SupervisorExistsAsync(zaposleni, cancellationToken))
        {
            // As in SQL Server, a missing employee takes precedence over a missing supervisor.
            return await ExistsAsync(zaposleni.Sifra, cancellationToken)
                ? throw MissingSupervisor(zaposleni)
                : false;
        }

        var result = await _zaposleni.ReplaceOneAsync(
            z => z.Sifra == zaposleni.Sifra,
            ZaposleniDocument.FromModel(zaposleni),
            cancellationToken: cancellationToken);

        return result.MatchedCount > 0;
    }

    public async Task<bool> DeleteAsync(int sifra, CancellationToken cancellationToken)
    {
        // Replaces the foreign key. An employee who supervises only themselves can be deleted.
        var supervisesOthers = await _zaposleni
            .Find(z => z.NadredjeniSifra == sifra && z.Sifra != sifra)
            .AnyAsync(cancellationToken);

        if (supervisesOthers)
        {
            throw new ConflictException($"Zaposleni '{sifra}' still supervises other employees.");
        }

        var result = await _zaposleni.DeleteOneAsync(z => z.Sifra == sifra, cancellationToken);

        return result.DeletedCount > 0;
    }

    private IAggregateFluent<ZaposleniWithSupervisor> WithSupervisor(IAggregateFluent<ZaposleniDocument> zaposleni) =>
        zaposleni.Lookup<ZaposleniDocument, ZaposleniDocument, ZaposleniWithSupervisor>(
            _zaposleni, z => z.NadredjeniSifra, n => n.Sifra, r => r.Nadredjeni);

    private async Task<bool> SupervisorExistsAsync(Zaposleni zaposleni, CancellationToken cancellationToken) =>
        zaposleni.NadredjeniSifra == zaposleni.Sifra
        || await ExistsAsync(zaposleni.NadredjeniSifra, cancellationToken);

    private Task<bool> ExistsAsync(int sifra, CancellationToken cancellationToken) =>
        _zaposleni.Find(z => z.Sifra == sifra).AnyAsync(cancellationToken);

    private static ConflictException MissingSupervisor(Zaposleni zaposleni) =>
        new($"The supervisor '{zaposleni.NadredjeniSifra}' does not exist.");
}
