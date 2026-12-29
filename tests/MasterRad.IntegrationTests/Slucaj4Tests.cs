using System.Net;
using System.Net.Http.Json;
using MasterRad.Api.Models;
using MasterRad.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MasterRad.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public class Slucaj4SqlServerTests(SqlServerFixture fixture) : Slucaj4Tests(fixture)
{
    protected override async Task<bool> DatabaseAcceptsAsync(string tip, string? drzava)
    {
        try
        {
            var value = drzava is null ? "NULL" : $"'{drzava}'";
            await fixture.ScalarAsync(
                $"INSERT INTO Dobavljac (Sifra, Naziv, Tip, Drzava) VALUES (1, 'X', '{tip}', {value});");
            return true;
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return false;
        }
    }
}

[Collection(MongoCollection.Name)]
public class Slucaj4MongoTests(MongoFixture fixture) : Slucaj4Tests(fixture)
{
    private IMongoCollection<BsonDocument> Dobavljaci => fixture.Database.GetCollection<BsonDocument>("dobavljaci");

    protected override async Task<bool> DatabaseAcceptsAsync(string tip, string? drzava)
    {
        var document = new BsonDocument { ["_id"] = 1, ["naziv"] = "X", ["tip"] = tip };
        if (drzava is not null)
        {
            document["drzava"] = drzava;
        }

        try
        {
            await Dobavljaci.InsertOneAsync(document);
            return true;
        }
        catch (MongoWriteException ex) when (ex.WriteError.Code == 121) // DocumentValidationFailure
        {
            return false;
        }
    }

    [Fact]
    public async Task Country_field_exists_only_for_a_foreign_supplier()
    {
        await CreateAsync(Strani);
        Assert.True((await SingleAsync()).Contains("drzava"));

        await PutAsync(Strani.Sifra, Strani with { Tip = "D", Drzava = null });
        Assert.False((await SingleAsync()).Contains("drzava"));

        Task<BsonDocument> SingleAsync() => Dobavljaci.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
    }
}

/// <summary>Case 4 (domestic and foreign suppliers): the same expectations for both databases.</summary>
public abstract class Slucaj4Tests(DatabaseFixture fixture) : IAsyncLifetime
{
    protected static readonly Dobavljac Domaci = new(1, "Домаћи д.о.о.", "Ulica 1", "Sirovine", "Čačak", "D", null);
    protected static readonly Dobavljac Strani = new(2, "Straniero", null, null, null, "S", "Italija");

    private HttpClient Client => fixture.Client;

    /// <summary>Writes straight to the database, bypassing the API's own validation.</summary>
    protected abstract Task<bool> DatabaseAcceptsAsync(string tip, string? drzava);

    public Task InitializeAsync() => fixture.ClearAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Both_types_can_be_created_and_read()
    {
        await CreateAsync(Strani);
        var created = await Client.PostAsJsonAsync("dobavljaci", Domaci);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(Domaci, await Client.GetFromJsonAsync<Dobavljac>(created.Headers.Location));
        Assert.Equal([Domaci, Strani], await Client.GetFromJsonAsync<List<Dobavljac>>("dobavljaci"));
    }

    [Fact]
    public async Task Supplier_can_be_updated_and_deleted()
    {
        await CreateAsync(Domaci);
        await CreateAsync(Strani);

        var changed = Strani with { Naziv = "Novi naziv", Adresa = "Via Roma 1", Drzava = "Шпанија" };
        Assert.Equal(HttpStatusCode.NoContent, (await PutAsync(2, changed)).StatusCode);
        Assert.Equal([Domaci, changed], await Client.GetFromJsonAsync<List<Dobavljac>>("dobavljaci"));

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("dobavljaci/2")).StatusCode);
        Assert.Equal([Domaci], await Client.GetFromJsonAsync<List<Dobavljac>>("dobavljaci"));
    }

    [Fact]
    public async Task Supplier_can_change_type_if_the_country_changes_with_it()
    {
        await CreateAsync(Domaci);
        var strani = Domaci with { Tip = "S", Drzava = "Italija" };

        Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync(1, Domaci with { Tip = "S" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await PutAsync(1, strani)).StatusCode);
        Assert.Equal(strani, await Client.GetFromJsonAsync<Dobavljac>("dobavljaci/1"));

        Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync(1, strani with { Tip = "D" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await PutAsync(1, Domaci)).StatusCode);
        Assert.Equal(Domaci, await Client.GetFromJsonAsync<Dobavljac>("dobavljaci/1"));
    }

    [Theory]
    [InlineData("D", "Srbija")]
    [InlineData("S", null)]
    [InlineData("S", "")]
    [InlineData("S", " ")]
    [InlineData("X", null)]
    [InlineData("X", "Italija")]
    [InlineData("d", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public async Task Invalid_combination_of_type_and_country_is_rejected(string? tip, string? drzava)
    {
        var response = await Client.PostAsJsonAsync(
            "dobavljaci", new { Sifra = 1, Naziv = "X", Tip = tip, Drzava = drzava });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty((await Client.GetFromJsonAsync<List<Dobavljac>>("dobavljaci"))!);
    }

    [Theory]
    [InlineData("D", null, true)]
    [InlineData("S", "Italija", true)]
    [InlineData("D", "Srbija", false)]
    [InlineData("S", null, false)]
    [InlineData("X", null, false)]
    [InlineData("X", "Italija", false)]
    public async Task Database_enforces_the_same_rule_without_the_api(string tip, string? drzava, bool accepted) =>
        Assert.Equal(accepted, await DatabaseAcceptsAsync(tip, drzava));

    [Fact]
    public async Task Blank_country_of_a_domestic_supplier_counts_as_none()
    {
        await CreateAsync(Domaci with { Drzava = "" });

        Assert.Equal(Domaci, await Client.GetFromJsonAsync<Dobavljac>("dobavljaci/1"));
    }

    [Fact]
    public async Task Key_is_required_and_unique()
    {
        await CreateAsync(Domaci);

        var duplicate = await Client.PostAsJsonAsync("dobavljaci", Strani with { Sifra = 1 });
        var withoutKey = await Client.PostAsJsonAsync("dobavljaci", new { Naziv = "X", Tip = "D" });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutKey.StatusCode);
        Assert.Equal(Domaci, await Client.GetFromJsonAsync<Dobavljac>("dobavljaci/1"));
    }

    [Fact]
    public async Task Missing_supplier_returns_not_found()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync("dobavljaci/9")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(9, Domaci)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync("dobavljaci/9")).StatusCode);
    }

    protected async Task CreateAsync(Dobavljac dobavljac) =>
        (await Client.PostAsJsonAsync("dobavljaci", dobavljac)).EnsureSuccessStatusCode();

    protected Task<HttpResponseMessage> PutAsync(int sifra, Dobavljac dobavljac) =>
        Client.PutAsJsonAsync($"dobavljaci/{sifra}", dobavljac);
}
