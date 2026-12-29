using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories.Mongo.Documents;
using MasterRad.Api.Testing;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace MasterRad.Api.Repositories.Mongo;

public class MongoSlucaj1TestRepository(IMongoDatabase database, MongoQueryMeter meter) : ISlucaj1TestRepository
{
    private const int BatchSize = 50_000;
    private const string StagingCollection = "studentiZaUnos";

    private static readonly string[] StudentCollection = [StudentDocument.CollectionName];
    private static readonly string[] StudentAndMestoCollections =
        [StudentDocument.CollectionName, MestoDocument.CollectionName];

    private static readonly FilterDefinition<StudentDocument> GeneratedStudenti =
        Builders<StudentDocument>.Filter.Regex(s => s.Mb, Slucaj1Generator.MbRegex);
    private static readonly FilterDefinition<MestoDocument> GeneratedMesta =
        Builders<MestoDocument>.Filter.Regex(m => m.PttBroj, Slucaj1Generator.PttRegex);

    private readonly IMongoCollection<StudentDocument> _studenti =
        database.GetCollection<StudentDocument>(StudentDocument.CollectionName);

    private readonly IMongoCollection<MestoDocument> _mesta =
        database.GetCollection<MestoDocument>(MestoDocument.CollectionName);

    private readonly IMongoCollection<ProizvodjacDocument> _proizvodjaci =
        database.GetCollection<ProizvodjacDocument>(ProizvodjacDocument.CollectionName);

    public async Task InsertGeneratedAsync(
        IEnumerable<Mesto> mesta, IEnumerable<Student> studenti, CancellationToken cancellationToken)
    {
        await InsertInBatchesAsync(_mesta, mesta.Select(MestoDocument.FromModel), cancellationToken);
        await InsertInBatchesAsync(_studenti, studenti.Select(StudentDocument.FromModel), cancellationToken);
        await meter.FlushAsync(cancellationToken);
    }

    public async Task<(long Studenti, long Mesta)> DeleteGeneratedAsync(CancellationToken cancellationToken)
    {
        var students = Builders<StudentDocument>.Filter;
        var usedByStudent = await _studenti
            .Find(students.Not(GeneratedStudenti)
                & (students.Regex(s => s.PttPrebivaliste, Slucaj1Generator.PttRegex)
                    | students.Regex(s => s.PttRodnoMesto, Slucaj1Generator.PttRegex)))
            .AnyAsync(cancellationToken);
        var usedBySeat = await _proizvodjaci
            .Find(Builders<ProizvodjacDocument>.Filter.Regex("sedista.pttBroj", Slucaj1Generator.PttRegex))
            .AnyAsync(cancellationToken);

        if (usedByStudent || usedBySeat)
        {
            throw new ConflictException(
                "A student or a seat that was not generated refers to a generated place. Change it first.");
        }

        var studenti = await _studenti.DeleteManyAsync(GeneratedStudenti, cancellationToken);
        var mesta = await _mesta.DeleteManyAsync(GeneratedMesta, cancellationToken);
        await meter.FlushAsync(cancellationToken);

        // MongoDB keeps the freed space in its files, which would distort the storage size of later tests.
        if (studenti.DeletedCount + mesta.DeletedCount > 0)
        {
            foreach (var collection in StudentAndMestoCollections)
            {
                await database.RunCommandAsync<BsonDocument>(
                    new BsonDocument { ["compact"] = collection, ["freeSpaceTargetMB"] = 1 },
                    cancellationToken: cancellationToken);
            }
        }

        return (studenti.DeletedCount, mesta.DeletedCount);
    }

    public async Task<int> CountGeneratedMestaAsync(CancellationToken cancellationToken) =>
        (int)await _mesta.CountDocumentsAsync(GeneratedMesta, cancellationToken: cancellationToken);

    public async Task<string?> GetLastGeneratedMbAsync(CancellationToken cancellationToken) =>
        (await _studenti.Find(GeneratedStudenti).SortByDescending(s => s.Mb).FirstOrDefaultAsync(cancellationToken))?.Mb;

    // db.studenti.find({ _id: mb })
    public Task<TestResult<Student>> FindByMbAsync(string mb, int maxRows, CancellationToken cancellationToken) =>
        MeasureFindAsync(Builders<StudentDocument>.Filter.Eq(s => s.Mb, mb), maxRows, cancellationToken);

    // db.studenti.find({ pttPrebivaliste: pttBroj })
    public Task<TestResult<Student>> FindByPrebivalisteAsync(
        string pttBroj, int maxRows, CancellationToken cancellationToken) =>
        MeasureFindAsync(
            Builders<StudentDocument>.Filter.Eq(s => s.PttPrebivaliste, pttBroj), maxRows, cancellationToken);

    public async Task<TestResult<StudentSaMestima>> GetWithPlacesAsync(
        int maxRows, CancellationToken cancellationToken)
    {
        // $lookup is always a left join and returns an array. $match drops students without a residence, like
        // INNER JOIN. $first is used instead of $unwind because MongoDB 8 can then run both joins in its newer
        // execution engine, which was about a third faster with the same result.
        PipelineDefinition<StudentDocument, StudentSaMestimaDocument> pipeline = new[]
        {
            BsonDocument.Parse("""
                { $lookup: { from: 'mesta', localField: 'pttPrebivaliste', foreignField: '_id', as: 'prebivaliste' } }
                """),
            BsonDocument.Parse("""
                { $lookup: { from: 'mesta', localField: 'pttRodnoMesto', foreignField: '_id', as: 'rodnoMesto' } }
                """),
            BsonDocument.Parse("{ $match: { prebivaliste: { $ne: [] } } }"),
            BsonDocument.Parse("""
                { $project: { ime: 1, prezime: 1,
                              mestoPrebivalista: { $first: '$prebivaliste.naziv' },
                              mestoRodjenja: { $first: '$rodnoMesto.naziv' } } }
                """)
        };

        var (result, command, metrics) = await meter.MeasureAsync(
            async comment =>
            {
                using var cursor = await _studenti.AggregateAsync(
                    pipeline, new AggregateOptions { Comment = comment }, cancellationToken);
                return await ReadAsync(cursor, d => d.ToModel(), maxRows, cancellationToken);
            },
            StudentAndMestoCollections, isWrite: false, cancellationToken);

        return new TestResult<StudentSaMestima>(command, metrics, result.Count, result.Rows);
    }

    public async Task<TestResult<Student>> InsertBatchAsync(
        IReadOnlyList<Student> studenti, int maxRows, CancellationToken cancellationToken)
    {
        // INSERT ... SELECT copies rows inside the server; $merge does the same between two collections.
        PipelineDefinition<StudentDocument, BsonDocument> pipeline = new[]
        {
            BsonDocument.Parse("{ $merge: { into: 'studenti', whenMatched: 'fail', whenNotMatched: 'insert' } }")
        };

        var staging = database.GetCollection<StudentDocument>(StagingCollection);
        await database.DropCollectionAsync(StagingCollection, cancellationToken);
        try
        {
            await InsertInBatchesAsync(staging, studenti.Select(StudentDocument.FromModel), cancellationToken);

            var (_, command, metrics) = await meter.MeasureAsync(
                async comment =>
                {
                    using var cursor = await staging.AggregateAsync(
                        pipeline, new AggregateOptions { Comment = comment }, cancellationToken);
                    return true;
                },
                StudentCollection, isWrite: true, cancellationToken);

            return new TestResult<Student>(command, metrics, studenti.Count, studenti.Take(maxRows).ToList());
        }
        finally
        {
            await database.DropCollectionAsync(StagingCollection, CancellationToken.None);
        }
    }

    // db.studenti.updateMany({ _id: { $gte: pocetniMb, $lte: krajnjiMb } }, { $set: { pttPrebivaliste: noviPttBroj } })
    public async Task<TestResult<Student>> UpdateBatchAsync(
        string pocetniMb, string krajnjiMb, string noviPttBroj, int maxRows, CancellationToken cancellationToken)
    {
        var (result, command, metrics) = await meter.MeasureAsync(
            comment => _studenti.UpdateManyAsync(
                Between(pocetniMb, krajnjiMb),
                Builders<StudentDocument>.Update.Set(s => s.PttPrebivaliste, noviPttBroj),
                new UpdateOptions { Comment = comment },
                cancellationToken),
            StudentCollection, isWrite: true, cancellationToken);

        // The changed documents are read only to be shown, after the measurement. A limit of 0 would mean "all".
        var rows = maxRows == 0
            ? []
            : await _studenti.Find(Between(pocetniMb, krajnjiMb)).SortBy(s => s.Mb).Limit(maxRows)
                .ToListAsync(cancellationToken);

        return new TestResult<Student>(command, metrics, result.MatchedCount, rows.ConvertAll(s => s.ToStudent()));
    }

    // db.studenti.deleteMany({ _id: { $gte: pocetniMb, $lte: krajnjiMb } })
    public async Task<TestResult<Student>> DeleteBatchAsync(
        string pocetniMb, string krajnjiMb, CancellationToken cancellationToken)
    {
        var (result, command, metrics) = await meter.MeasureAsync(
            comment => _studenti.DeleteManyAsync(
                Between(pocetniMb, krajnjiMb), new DeleteOptions { Comment = comment }, cancellationToken),
            StudentCollection, isWrite: true, cancellationToken);

        return new TestResult<Student>(command, metrics, result.DeletedCount, []);
    }

    private async Task<TestResult<Student>> MeasureFindAsync(
        FilterDefinition<StudentDocument> filter, int maxRows, CancellationToken cancellationToken)
    {
        var (result, command, metrics) = await meter.MeasureAsync(
            async comment =>
            {
                using var cursor = await _studenti.FindAsync(
                    filter, new FindOptions<StudentDocument> { Comment = comment }, cancellationToken);
                return await ReadAsync(cursor, s => s.ToStudent(), maxRows, cancellationToken);
            },
            StudentCollection, isWrite: false, cancellationToken);

        return new TestResult<Student>(command, metrics, result.Count, result.Rows);
    }

    /// <summary>Reads and maps every document, but keeps only the first ones.</summary>
    private static async Task<(long Count, List<TRow> Rows)> ReadAsync<TDocument, TRow>(
        IAsyncCursor<TDocument> cursor, Func<TDocument, TRow> map, int maxRows, CancellationToken cancellationToken)
    {
        long count = 0;
        var rows = new List<TRow>();
        while (await cursor.MoveNextAsync(cancellationToken))
        {
            foreach (var document in cursor.Current)
            {
                var row = map(document);
                if (count++ < maxRows)
                {
                    rows.Add(row);
                }
            }
        }

        return (count, rows);
    }

    private static async Task InsertInBatchesAsync<TDocument>(
        IMongoCollection<TDocument> collection, IEnumerable<TDocument> documents, CancellationToken cancellationToken)
    {
        foreach (var batch in documents.Chunk(BatchSize))
        {
            await collection.InsertManyAsync(
                batch, new InsertManyOptions { IsOrdered = false }, cancellationToken);
        }
    }

    private static FilterDefinition<StudentDocument> Between(string pocetniMb, string krajnjiMb) =>
        Builders<StudentDocument>.Filter.Gte(s => s.Mb, pocetniMb)
        & Builders<StudentDocument>.Filter.Lte(s => s.Mb, krajnjiMb);

    private class StudentSaMestimaDocument
    {
        [BsonId]
        public required string Mb { get; init; }

        [BsonElement("ime")]
        public required string Ime { get; init; }

        [BsonElement("prezime")]
        public required string Prezime { get; init; }

        [BsonElement("mestoPrebivalista")]
        public required string MestoPrebivalista { get; init; }

        [BsonElement("mestoRodjenja")]
        public string? MestoRodjenja { get; init; }

        public StudentSaMestima ToModel() => new(Mb, Ime, Prezime, MestoPrebivalista, MestoRodjenja);
    }
}
