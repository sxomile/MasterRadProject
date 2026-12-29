using System.Net;
using MasterRad.IntegrationTests.Infrastructure;

namespace MasterRad.IntegrationTests;

[Collection(MongoCollection.Name)]
public class RoutingTests(MongoFixture fixture)
{
    [Fact]
    public async Task Unknown_database_returns_not_found() =>
        Assert.Equal(HttpStatusCode.NotFound, (await fixture.Client.GetAsync("/api/oracle/mesta")).StatusCode);
}
