using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories.Mongo.Documents;
using MongoDB.Driver;

namespace MasterRad.Api.Repositories.Mongo;

public class MongoProizvodjacRepository(IMongoDatabase database) : IProizvodjacRepository
{
    private static readonly FilterDefinitionBuilder<ProizvodjacDocument> Filter = Builders<ProizvodjacDocument>.Filter;
    private static readonly UpdateDefinitionBuilder<ProizvodjacDocument> Update = Builders<ProizvodjacDocument>.Update;

    private readonly IMongoCollection<ProizvodjacDocument> _proizvodjaci =
        database.GetCollection<ProizvodjacDocument>(ProizvodjacDocument.CollectionName);

    private readonly IMongoCollection<MestoDocument> _mesta =
        database.GetCollection<MestoDocument>(MestoDocument.CollectionName);

    private readonly IMongoCollection<BrojacDocument> _brojaci =
        database.GetCollection<BrojacDocument>(BrojacDocument.CollectionName);

    public async Task<IReadOnlyList<ProizvodjacDetails>> GetAllAsync(CancellationToken cancellationToken)
    {
        var documents = await WithPlaces(_proizvodjaci.Aggregate().SortBy(p => p.ProizvodjacId))
            .ToListAsync(cancellationToken);

        return documents.ConvertAll(p => p.ToModel());
    }

    public async Task<ProizvodjacDetails?> GetByIdAsync(int proizvodjacId, CancellationToken cancellationToken)
    {
        var document = await WithPlaces(_proizvodjaci.Aggregate().Match(p => p.ProizvodjacId == proizvodjacId))
            .FirstOrDefaultAsync(cancellationToken);

        return document?.ToModel();
    }

    public async Task<int> InsertAsync(Proizvodjac proizvodjac, CancellationToken cancellationToken)
    {
        var document = new ProizvodjacDocument
        {
            ProizvodjacId = await NextIdAsync(cancellationToken),
            Naziv = proizvodjac.Naziv,
            SkraceniNaziv = proizvodjac.SkraceniNaziv,
            Telefon = proizvodjac.Telefon,
            Email = proizvodjac.Email,
            WebSajt = proizvodjac.WebSajt,
            GodinaOsnivanja = proizvodjac.GodinaOsnivanja,
            Delatnost = proizvodjac.Delatnost,
            StatusAktivan = proizvodjac.StatusAktivan
        };

        await _proizvodjaci.InsertOneAsync(document, cancellationToken: cancellationToken);

        return document.ProizvodjacId;
    }

    public async Task<bool> UpdateAsync(Proizvodjac proizvodjac, CancellationToken cancellationToken)
    {
        // Only the manufacturer's own fields: replacing the whole document would overwrite the embedded seats.
        var update = Update.Combine(
            Update.Set(p => p.Naziv, proizvodjac.Naziv),
            Update.SetOrUnset(p => p.SkraceniNaziv, proizvodjac.SkraceniNaziv),
            Update.SetOrUnset(p => p.Telefon, proizvodjac.Telefon),
            Update.SetOrUnset(p => p.Email, proizvodjac.Email),
            Update.SetOrUnset(p => p.WebSajt, proizvodjac.WebSajt),
            Update.SetOrUnset(p => p.GodinaOsnivanja, proizvodjac.GodinaOsnivanja),
            Update.SetOrUnset(p => p.Delatnost, proizvodjac.Delatnost),
            Update.SetOrUnset(p => p.StatusAktivan, proizvodjac.StatusAktivan));

        var result = await _proizvodjaci.UpdateOneAsync(
            p => p.ProizvodjacId == proizvodjac.ProizvodjacId, update, cancellationToken: cancellationToken);

        return result.MatchedCount > 0;
    }

    public async Task<bool> DeleteAsync(int proizvodjacId, CancellationToken cancellationToken)
    {
        // The condition is part of the delete, so a seat cannot be added in between.
        var result = await _proizvodjaci.DeleteOneAsync(
            Filter.Eq(p => p.ProizvodjacId, proizvodjacId) & Filter.Size(p => p.Sedista, 0), cancellationToken);

        if (result.DeletedCount > 0)
        {
            return true;
        }

        return await ExistsAsync(proizvodjacId, cancellationToken)
            ? throw new ConflictException($"Proizvodjac '{proizvodjacId}' still has seats.")
            : false;
    }

    public async Task<bool> AddSedisteAsync(Sediste sediste, CancellationToken cancellationToken)
    {
        // Replaces the foreign key to Mesto; as in SQL Server, a missing manufacturer takes precedence.
        if (!await _mesta.Find(m => m.PttBroj == sediste.PttBroj).AnyAsync(cancellationToken))
        {
            return await ExistsAsync(sediste.ProizvodjacId, cancellationToken)
                ? throw new ConflictException($"Mesto '{sediste.PttBroj}' does not exist.")
                : false;
        }

        // Replaces the composite primary key: the seat is added only if the array does not contain it yet.
        var withoutThisSeat = Filter.Not(
            Filter.ElemMatch(p => p.Sedista, s => s.PttBroj == sediste.PttBroj && s.Od == sediste.Od));

        var result = await _proizvodjaci.UpdateOneAsync(
            Filter.Eq(p => p.ProizvodjacId, sediste.ProizvodjacId) & withoutThisSeat,
            Update.Push(p => p.Sedista, new SedisteDocument { PttBroj = sediste.PttBroj, Od = sediste.Od }),
            cancellationToken: cancellationToken);

        if (result.MatchedCount > 0)
        {
            return true;
        }

        return await ExistsAsync(sediste.ProizvodjacId, cancellationToken)
            ? throw new ConflictException("The manufacturer already has this seat from the same date.")
            : false;
    }

    public async Task<bool> DeleteSedisteAsync(Sediste sediste, CancellationToken cancellationToken)
    {
        var result = await _proizvodjaci.UpdateOneAsync(
            p => p.ProizvodjacId == sediste.ProizvodjacId,
            Update.PullFilter(p => p.Sedista, s => s.PttBroj == sediste.PttBroj && s.Od == sediste.Od),
            cancellationToken: cancellationToken);

        return result.ModifiedCount > 0;
    }

    private IAggregateFluent<ProizvodjacWithPlaces> WithPlaces(IAggregateFluent<ProizvodjacDocument> proizvodjaci) =>
        proizvodjaci.Lookup<MestoDocument, ProizvodjacWithPlaces>(
            MestoDocument.CollectionName, "sedista.pttBroj", "_id", "mesta");

    private Task<bool> ExistsAsync(int proizvodjacId, CancellationToken cancellationToken) =>
        _proizvodjaci.Find(p => p.ProizvodjacId == proizvodjacId).AnyAsync(cancellationToken);

    /// <summary>Atomically takes the next number. Like IDENTITY, it may leave gaps but never repeats a value.</summary>
    private async Task<int> NextIdAsync(CancellationToken cancellationToken)
    {
        var brojac = await _brojaci.FindOneAndUpdateAsync<BrojacDocument>(
            b => b.Kolekcija == ProizvodjacDocument.CollectionName,
            Builders<BrojacDocument>.Update.Inc(b => b.Vrednost, 1),
            new FindOneAndUpdateOptions<BrojacDocument> { IsUpsert = true, ReturnDocument = ReturnDocument.After },
            cancellationToken);

        return brojac.Vrednost;
    }
}
