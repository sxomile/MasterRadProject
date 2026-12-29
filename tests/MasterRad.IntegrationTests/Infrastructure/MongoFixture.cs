using MongoDB.Bson;
using MongoDB.Driver;

namespace MasterRad.IntegrationTests.Infrastructure;

public class MongoFixture : DatabaseFixture
{
    private readonly MongoClient _client = new(MongoServer);

    public IMongoDatabase Database => _client.GetDatabase(TestDatabase);

    protected override string RouteSegment => "mongo";

    protected override async Task RecreateDatabaseAsync()
    {
        await _client.DropDatabaseAsync(TestDatabase);

        // The validators come from the setup files, so the tests always match them.
        const string suffix = ".validator.json";
        foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Validators"), "*" + suffix))
        {
            await Database.CreateCollectionAsync(
                Path.GetFileName(file)[..^suffix.Length],
                new CreateCollectionOptions<BsonDocument>
                {
                    Validator = BsonDocument.Parse(await File.ReadAllTextAsync(file))
                });
        }
    }

    public override async Task ClearAsync()
    {
        foreach (var name in await (await Database.ListCollectionNamesAsync()).ToListAsync())
        {
            await Database.GetCollection<BsonDocument>(name)
                .DeleteManyAsync(FilterDefinition<BsonDocument>.Empty);
        }
    }
}
