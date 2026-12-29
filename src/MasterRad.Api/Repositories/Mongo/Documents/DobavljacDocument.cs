using MasterRad.Api.Models;
using MongoDB.Bson.Serialization.Attributes;

namespace MasterRad.Api.Repositories.Mongo.Documents;

/// <summary>
/// Domestic and foreign suppliers share one collection and differ by "tip". The collection's validator
/// (database/mongodb/dobavljaci.validator.json) replaces the CHECK constraints.
/// </summary>
public class DobavljacDocument
{
    public const string CollectionName = "dobavljaci";

    [BsonId]
    public required int Sifra { get; init; }

    [BsonElement("naziv")]
    public required string Naziv { get; init; }

    [BsonElement("adresa"), BsonIgnoreIfNull]
    public string? Adresa { get; init; }

    [BsonElement("vrsta"), BsonIgnoreIfNull]
    public string? Vrsta { get; init; }

    [BsonElement("mesto"), BsonIgnoreIfNull]
    public string? Mesto { get; init; }

    [BsonElement("tip")]
    public required string Tip { get; init; }

    /// <summary>Exists only in documents of foreign suppliers.</summary>
    [BsonElement("drzava"), BsonIgnoreIfNull]
    public string? Drzava { get; init; }

    public static DobavljacDocument FromModel(Dobavljac dobavljac) => new()
    {
        Sifra = dobavljac.Sifra,
        Naziv = dobavljac.Naziv,
        Adresa = dobavljac.Adresa,
        Vrsta = dobavljac.Vrsta,
        Mesto = dobavljac.Mesto,
        Tip = dobavljac.Tip,
        Drzava = dobavljac.Drzava
    };

    public Dobavljac ToModel() => new(Sifra, Naziv, Adresa, Vrsta, Mesto, Tip, Drzava);
}
