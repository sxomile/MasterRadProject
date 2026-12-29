using MasterRad.Api.Models;
using MongoDB.Bson.Serialization.Attributes;

namespace MasterRad.Api.Repositories.Mongo.Documents;

/// <summary>
/// The seat history is embedded: it is small, belongs to one manufacturer and is read together with it.
/// Optional fields are left out of the document when they have no value.
/// </summary>
public class ProizvodjacDocument
{
    public const string CollectionName = "proizvodjaci";

    [BsonId]
    public required int ProizvodjacId { get; init; }

    [BsonElement("naziv")]
    public required string Naziv { get; init; }

    [BsonElement("skraceniNaziv"), BsonIgnoreIfNull]
    public string? SkraceniNaziv { get; init; }

    [BsonElement("telefon"), BsonIgnoreIfNull]
    public string? Telefon { get; init; }

    [BsonElement("email"), BsonIgnoreIfNull]
    public string? Email { get; init; }

    [BsonElement("webSajt"), BsonIgnoreIfNull]
    public string? WebSajt { get; init; }

    [BsonElement("godinaOsnivanja"), BsonIgnoreIfNull]
    public int? GodinaOsnivanja { get; init; }

    [BsonElement("delatnost"), BsonIgnoreIfNull]
    public string? Delatnost { get; init; }

    [BsonElement("statusAktivan"), BsonIgnoreIfNull]
    public bool? StatusAktivan { get; init; }

    /// <summary>Always stored, even when empty, because deleting a manufacturer tests for an empty array.</summary>
    [BsonElement("sedista")]
    public List<SedisteDocument> Sedista { get; init; } = [];
}

/// <summary>Datum has no attributes besides its key, so it becomes a plain value here.</summary>
public class SedisteDocument
{
    [BsonElement("pttBroj")]
    public required string PttBroj { get; init; }

    [BsonElement("od")]
    public required DateOnly Od { get; init; }
}

/// <summary>The result of joining a manufacturer with the places of its seats through $lookup; never stored.</summary>
public class ProizvodjacWithPlaces : ProizvodjacDocument
{
    [BsonElement("mesta")]
    public List<MestoDocument> Mesta { get; init; } = [];

    public ProizvodjacDetails ToModel()
    {
        // $lookup returns each place once, even if the manufacturer had its seat there several times.
        var mesta = Mesta.ToDictionary(m => m.PttBroj, m => m.ToModel());

        return new ProizvodjacDetails(
            ProizvodjacId, Naziv, SkraceniNaziv, Telefon, Email, WebSajt, GodinaOsnivanja, Delatnost, StatusAktivan,
            Sedista
                .OrderBy(s => s.Od)
                .ThenBy(s => s.PttBroj, StringComparer.Ordinal)
                .Select(s => new SedisteDetails(mesta[s.PttBroj], s.Od))
                .ToList());
    }
}
