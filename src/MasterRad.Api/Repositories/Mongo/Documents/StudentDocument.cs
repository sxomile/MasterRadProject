using MasterRad.Api.Models;
using MongoDB.Bson.Serialization.Attributes;

namespace MasterRad.Api.Repositories.Mongo.Documents;

/// <summary>Places are referenced by key, because they are shared and exist independently of students.</summary>
public class StudentDocument
{
    public const string CollectionName = "studenti";

    [BsonId]
    public required string Mb { get; init; }

    [BsonElement("brojIndeksa")]
    public required string BrojIndeksa { get; init; }

    [BsonElement("ime")]
    public required string Ime { get; init; }

    [BsonElement("prezime")]
    public required string Prezime { get; init; }

    [BsonElement("adresa")]
    public required string Adresa { get; init; }

    [BsonElement("pttPrebivaliste")]
    public required string PttPrebivaliste { get; init; }

    /// <summary>Left out of the document when the birthplace is unknown.</summary>
    [BsonElement("pttRodnoMesto"), BsonIgnoreIfNull]
    public string? PttRodnoMesto { get; init; }

    public static StudentDocument FromModel(Student student) => new()
    {
        Mb = student.Mb,
        BrojIndeksa = student.BrojIndeksa,
        Ime = student.Ime,
        Prezime = student.Prezime,
        Adresa = student.Adresa,
        PttPrebivaliste = student.PttBrojPrebivaliste,
        PttRodnoMesto = student.PttBrojRodnoMesto
    };

    public Student ToStudent() =>
        new(Mb, BrojIndeksa, Ime, Prezime, Adresa, PttPrebivaliste, PttRodnoMesto);
}

/// <summary>The result of joining a student with both places through $lookup; never stored.</summary>
public class StudentWithPlaces : StudentDocument
{
    [BsonElement("prebivaliste")]
    public List<MestoDocument> Prebivaliste { get; init; } = [];

    [BsonElement("rodnoMesto")]
    public List<MestoDocument> RodnoMesto { get; init; } = [];

    public StudentDetails ToModel() => new(
        Mb, BrojIndeksa, Ime, Prezime, Adresa,
        Prebivaliste.Single().ToModel(),
        RodnoMesto.SingleOrDefault()?.ToModel());
}
