namespace MasterRad.IntegrationTests.Infrastructure;

// Tests that share a database run one after another; the two databases are tested in parallel.

[CollectionDefinition(Name)]
public class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SQL Server";
}

[CollectionDefinition(Name)]
public class MongoCollection : ICollectionFixture<MongoFixture>
{
    public const string Name = "MongoDB";
}
