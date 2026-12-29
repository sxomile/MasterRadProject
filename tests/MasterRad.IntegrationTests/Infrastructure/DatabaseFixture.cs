using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MasterRad.IntegrationTests.Infrastructure;

/// <summary>Hosts the API against a dedicated test database, never against MasterRadDb.</summary>
public abstract class DatabaseFixture : IAsyncLifetime
{
    protected const string TestDatabase = "MasterRadIntegrationTests";
    protected const string SqlServer = @"Server=.\SQLEXPRESS;Integrated Security=True;TrustServerCertificate=True";
    protected const string MongoServer = "mongodb://localhost:27017";

    private WebApplicationFactory<Program>? _factory;

    public HttpClient Client { get; private set; } = null!;

    /// <summary>The route segment that selects the database: "sql" or "mongo".</summary>
    protected abstract string RouteSegment { get; }

    /// <summary>Drops and recreates the test database.</summary>
    protected abstract Task RecreateDatabaseAsync();

    /// <summary>Removes all data; called before each test.</summary>
    public abstract Task ClearAsync();

    public async Task InitializeAsync()
    {
        await RecreateDatabaseAsync();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:SqlServer", $"{SqlServer};Database={TestDatabase}");
            builder.UseSetting("ConnectionStrings:Mongo", $"{MongoServer}/{TestDatabase}");
        });

        Client = _factory.CreateClient();
        Client.BaseAddress = new Uri(Client.BaseAddress!, $"api/{RouteSegment}/");
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }
}
