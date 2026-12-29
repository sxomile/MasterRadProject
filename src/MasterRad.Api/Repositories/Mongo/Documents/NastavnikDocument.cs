using MasterRad.Api.Models;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MasterRad.Api.Repositories.Mongo.Documents;

/// <summary>
/// Salaries are embedded: a weak entity has no meaning without its owner, and it is read and deleted with it.
/// Optional fields are left out of the document when they have no value.
/// </summary>
public class NastavnikDocument
{
    public const string CollectionName = "nastavnici";

    [BsonId]
    public required string MaticniBroj { get; init; }

    [BsonElement("ime"), BsonIgnoreIfNull]
    public string? Ime { get; init; }

    [BsonElement("prezime"), BsonIgnoreIfNull]
    public string? Prezime { get; init; }

    [BsonElement("plate")]
    public List<PlataDocument> Plate { get; init; } = [];

    public NastavnikDetails ToModel() => new(
        MaticniBroj, Ime, Prezime, Plate.OrderBy(p => p.RedniBroj).Select(p => p.ToModel()).ToList());
}

/// <summary>The teacher's key is not repeated here, because the enclosing document already gives it.</summary>
public class PlataDocument
{
    [BsonElement("redniBroj")]
    public required int RedniBroj { get; init; }

    [BsonElement("datumIsplate"), BsonIgnoreIfNull]
    public DateTime? DatumIsplate { get; init; }

    [BsonElement("iznos"), BsonIgnoreIfNull, BsonRepresentation(BsonType.Decimal128)]
    public decimal? Iznos { get; init; }

    // MongoDB stores dates in UTC and would shift a value without a time zone by the server's offset.
    // Marking it as UTC keeps the date and time exactly as given, like DATETIME does.
    public static PlataDocument FromModel(Plata plata) => new()
    {
        RedniBroj = plata.RedniBroj,
        DatumIsplate = WithKind(plata.DatumIsplate, DateTimeKind.Utc),
        Iznos = plata.Iznos
    };

    public PlataDetails ToModel() => new(RedniBroj, WithKind(DatumIsplate, DateTimeKind.Unspecified), Iznos);

    private static DateTime? WithKind(DateTime? value, DateTimeKind kind) =>
        value is { } dateTime ? DateTime.SpecifyKind(dateTime, kind) : null;
}
