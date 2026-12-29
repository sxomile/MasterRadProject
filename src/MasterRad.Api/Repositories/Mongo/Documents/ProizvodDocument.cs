using MasterRad.Api.Models;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MasterRad.Api.Repositories.Mongo.Documents;

/// <summary>
/// One document per product, whatever its type. The collection's validator (database/mongodb/proizvodi.validator.json)
/// keeps the specialization total and disjoint. An assembly embeds its list of components but only refers to
/// the products themselves, because one product can be used in many assemblies.
/// </summary>
public class ProizvodDocument
{
    public const string CollectionName = "proizvodi";

    [BsonId]
    public required int Sifra { get; init; }

    [BsonElement("naziv")]
    public required string Naziv { get; init; }

    [BsonElement("vrsta")]
    public required string Vrsta { get; init; }

    /// <summary>Only parts have this field.</summary>
    [BsonElement("tezina"), BsonIgnoreIfNull, BsonRepresentation(BsonType.Decimal128)]
    public decimal? Tezina { get; init; }

    /// <summary>Only parts have this field.</summary>
    [BsonElement("cena"), BsonIgnoreIfNull, BsonRepresentation(BsonType.Decimal128)]
    public decimal? Cena { get; init; }

    /// <summary>Only assemblies have this field; it is empty until components are added.</summary>
    [BsonElement("stavke"), BsonIgnoreIfNull]
    public List<StavkaDocument>? Stavke { get; init; }

    public static ProizvodDocument FromModel(Proizvod proizvod) => new()
    {
        Sifra = proizvod.Sifra,
        Naziv = proizvod.Naziv,
        Vrsta = proizvod.Vrsta,
        Tezina = proizvod.Tezina,
        Cena = proizvod.Cena,
        Stavke = proizvod.Vrsta == VrstaProizvoda.Sklop ? [] : null
    };
}

public class StavkaDocument
{
    [BsonElement("proizvodSifra")]
    public required int ProizvodSifra { get; init; }

    [BsonElement("kolicina")]
    public required int Kolicina { get; init; }
}

/// <summary>The part of a component's own document that is shown in the assembly.</summary>
[BsonIgnoreExtraElements]
public class KomponentaDocument
{
    [BsonId]
    public required int Sifra { get; init; }

    [BsonElement("naziv")]
    public required string Naziv { get; init; }

    [BsonElement("vrsta")]
    public required string Vrsta { get; init; }
}

/// <summary>The result of joining a product with its components through $lookup; never stored.</summary>
public class ProizvodWithComponents : ProizvodDocument
{
    [BsonElement("komponente")]
    public List<KomponentaDocument> Komponente { get; init; } = [];

    public ProizvodDetails ToModel()
    {
        var komponente = Komponente.ToDictionary(k => k.Sifra);

        return new ProizvodDetails(
            Sifra, Naziv, Vrsta, Tezina, Cena,
            Stavke?
                .OrderBy(s => s.ProizvodSifra)
                .Select(s => new StavkaDetails(
                    s.ProizvodSifra,
                    komponente[s.ProizvodSifra].Naziv,
                    komponente[s.ProizvodSifra].Vrsta,
                    s.Kolicina))
                .ToList());
    }
}
