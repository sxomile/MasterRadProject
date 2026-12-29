using MongoDB.Bson.Serialization.Attributes;

namespace MasterRad.Api.Repositories.Mongo.Documents;

/// <summary>The last number given out for a collection; stands in for IDENTITY.</summary>
public class BrojacDocument
{
    public const string CollectionName = "brojaci";

    [BsonId]
    public required string Kolekcija { get; init; }

    [BsonElement("vrednost")]
    public required int Vrednost { get; init; }
}
