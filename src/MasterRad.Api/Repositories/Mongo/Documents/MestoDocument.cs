using MasterRad.Api.Models;
using MongoDB.Bson.Serialization.Attributes;

namespace MasterRad.Api.Repositories.Mongo.Documents;

public class MestoDocument
{
    public const string CollectionName = "mesta";

    [BsonId]
    public required string PttBroj { get; init; }

    [BsonElement("naziv")]
    public required string Naziv { get; init; }

    [BsonElement("skracenica")]
    public required string Skracenica { get; init; }

    public static MestoDocument FromModel(Mesto mesto) => new()
    {
        PttBroj = mesto.PttBroj,
        Naziv = mesto.Naziv,
        Skracenica = mesto.Skracenica
    };

    public Mesto ToModel() => new(PttBroj, Naziv, Skracenica);
}
