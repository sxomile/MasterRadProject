using MasterRad.Api.Models;
using MongoDB.Bson.Serialization.Attributes;

namespace MasterRad.Api.Repositories.Mongo.Documents;

/// <summary>
/// The supervisor is referenced by key. Embedding subordinates would nest documents without a limit,
/// and moving an employee to another supervisor would mean moving a whole subtree.
/// </summary>
public class ZaposleniDocument
{
    public const string CollectionName = "zaposleni";

    [BsonId]
    public required int Sifra { get; init; }

    [BsonElement("ime")]
    public required string Ime { get; init; }

    [BsonElement("prezime")]
    public required string Prezime { get; init; }

    [BsonElement("nadredjeniSifra")]
    public required int NadredjeniSifra { get; init; }

    public static ZaposleniDocument FromModel(Zaposleni zaposleni) => new()
    {
        Sifra = zaposleni.Sifra,
        Ime = zaposleni.Ime,
        Prezime = zaposleni.Prezime,
        NadredjeniSifra = zaposleni.NadredjeniSifra
    };
}

/// <summary>The result of joining an employee with the supervisor through $lookup; never stored.</summary>
public class ZaposleniWithSupervisor : ZaposleniDocument
{
    [BsonElement("nadredjeni")]
    public List<ZaposleniDocument> Nadredjeni { get; init; } = [];

    public ZaposleniDetails ToModel()
    {
        var nadredjeni = Nadredjeni.Single();
        return new ZaposleniDetails(
            Sifra, Ime, Prezime, new Nadredjeni(nadredjeni.Sifra, nadredjeni.Ime, nadredjeni.Prezime));
    }
}
