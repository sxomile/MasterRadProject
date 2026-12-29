using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories.Mongo.Documents;
using MongoDB.Driver;
using MongoDB.Driver.Linq;

namespace MasterRad.Api.Repositories.Mongo;

public class MongoProizvodRepository(IMongoDatabase database) : IProizvodRepository
{
    private static readonly FilterDefinitionBuilder<ProizvodDocument> Filter = Builders<ProizvodDocument>.Filter;
    private static readonly UpdateDefinitionBuilder<ProizvodDocument> Update = Builders<ProizvodDocument>.Update;

    private readonly IMongoCollection<ProizvodDocument> _proizvodi =
        database.GetCollection<ProizvodDocument>(ProizvodDocument.CollectionName);

    public async Task<IReadOnlyList<ProizvodDetails>> GetAllAsync(CancellationToken cancellationToken)
    {
        var documents = await WithComponents(_proizvodi.Aggregate().SortBy(p => p.Sifra))
            .ToListAsync(cancellationToken);

        return documents.ConvertAll(p => p.ToModel());
    }

    public async Task<ProizvodDetails?> GetByIdAsync(int sifra, CancellationToken cancellationToken)
    {
        var document = await WithComponents(_proizvodi.Aggregate().Match(p => p.Sifra == sifra))
            .FirstOrDefaultAsync(cancellationToken);

        return document?.ToModel();
    }

    public async Task InsertAsync(Proizvod proizvod, CancellationToken cancellationToken)
    {
        try
        {
            await _proizvodi.InsertOneAsync(
                ProizvodDocument.FromModel(proizvod), cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.IsDuplicateKey())
        {
            throw new ConflictException($"Proizvod '{proizvod.Sifra}' already exists.", ex);
        }
    }

    public async Task<bool> UpdateAsync(Proizvod proizvod, CancellationToken cancellationToken)
    {
        // Only the product's own fields: replacing the whole document would overwrite the embedded components.
        var update = Update.Set(p => p.Naziv, proizvod.Naziv);
        if (proizvod.Vrsta == VrstaProizvoda.Deo)
        {
            update = update.Set(p => p.Tezina, proizvod.Tezina).Set(p => p.Cena, proizvod.Cena);
        }

        var result = await _proizvodi.UpdateOneAsync(
            p => p.Sifra == proizvod.Sifra && p.Vrsta == proizvod.Vrsta,
            update,
            cancellationToken: cancellationToken);

        if (result.MatchedCount > 0)
        {
            return true;
        }

        return await ExistsAsync(proizvod.Sifra, cancellationToken)
            ? throw new ConflictException($"The type of Proizvod '{proizvod.Sifra}' cannot be changed.")
            : false;
    }

    public async Task<bool> DeleteAsync(int sifra, CancellationToken cancellationToken)
    {
        // Replaces the foreign key from Sastavnica to the component.
        var isComponent = await _proizvodi
            .Find(Filter.ElemMatch(p => p.Stavke, s => s.ProizvodSifra == sifra))
            .AnyAsync(cancellationToken);

        if (!isComponent)
        {
            // The condition is part of the delete, so a component cannot be added to this assembly in between.
            var withoutComponents = Filter.Exists("stavke.0", false);
            var result = await _proizvodi.DeleteOneAsync(
                Filter.Eq(p => p.Sifra, sifra) & withoutComponents, cancellationToken);

            if (result.DeletedCount > 0)
            {
                return true;
            }

            if (!await ExistsAsync(sifra, cancellationToken))
            {
                return false;
            }
        }

        throw new ConflictException($"Proizvod '{sifra}' is a component of an assembly or has components.");
    }

    public async Task<bool> AddStavkaAsync(Stavka stavka, CancellationToken cancellationToken)
    {
        var componentExists = await ExistsAsync(stavka.ProizvodSifra, cancellationToken);

        if (componentExists)
        {
            // Replaces the composite primary key: added only if the assembly does not contain the product yet.
            var result = await _proizvodi.UpdateOneAsync(
                Filter.Eq(p => p.Sifra, stavka.SklopSifra)
                    & Filter.Eq(p => p.Vrsta, VrstaProizvoda.Sklop)
                    & Filter.Not(Filter.ElemMatch(p => p.Stavke, s => s.ProizvodSifra == stavka.ProizvodSifra)),
                Update.Push(p => p.Stavke, ToDocument(stavka)),
                cancellationToken: cancellationToken);

            if (result.MatchedCount > 0)
            {
                return true;
            }
        }

        // Nothing was written; find out why, in the same order as SQL Server reports it.
        var sklop = await _proizvodi.Find(p => p.Sifra == stavka.SklopSifra).FirstOrDefaultAsync(cancellationToken);

        if (sklop is null)
        {
            return false;
        }

        if (sklop.Vrsta != VrstaProizvoda.Sklop)
        {
            throw new ConflictException($"Proizvod '{stavka.SklopSifra}' is not an assembly.");
        }

        throw new ConflictException(componentExists
            ? $"Proizvod '{stavka.ProizvodSifra}' is already in assembly '{stavka.SklopSifra}'."
            : $"Proizvod '{stavka.ProizvodSifra}' does not exist.");
    }

    public async Task<bool> UpdateStavkaAsync(Stavka stavka, CancellationToken cancellationToken)
    {
        var result = await _proizvodi.UpdateOneAsync(
            Filter.Eq(p => p.Sifra, stavka.SklopSifra)
                & Filter.ElemMatch(p => p.Stavke, s => s.ProizvodSifra == stavka.ProizvodSifra),
            Update.Set(p => p.Stavke!.FirstMatchingElement(), ToDocument(stavka)),
            cancellationToken: cancellationToken);

        return result.MatchedCount > 0;
    }

    public async Task<bool> DeleteStavkaAsync(int sklopSifra, int proizvodSifra, CancellationToken cancellationToken)
    {
        // Only an assembly has the array: $pull on a part would match nothing and change nothing.
        var result = await _proizvodi.UpdateOneAsync(
            p => p.Sifra == sklopSifra,
            Update.PullFilter(p => p.Stavke, s => s.ProizvodSifra == proizvodSifra),
            cancellationToken: cancellationToken);

        return result.ModifiedCount > 0;
    }

    // The components' own components are not shown, so they are dropped before the result leaves the server.
    private static IAggregateFluent<ProizvodWithComponents> WithComponents(
        IAggregateFluent<ProizvodDocument> proizvodi) =>
        proizvodi
            .Lookup<KomponentaDocument, ProizvodWithComponents>(
                ProizvodDocument.CollectionName, "stavke.proizvodSifra", "_id", "komponente")
            .Project<ProizvodWithComponents>(
                Builders<ProizvodWithComponents>.Projection.Exclude("komponente.stavke"));

    private Task<bool> ExistsAsync(int sifra, CancellationToken cancellationToken) =>
        _proizvodi.Find(p => p.Sifra == sifra).AnyAsync(cancellationToken);

    private static StavkaDocument ToDocument(Stavka stavka) =>
        new() { ProizvodSifra = stavka.ProizvodSifra, Kolicina = stavka.Kolicina };
}
