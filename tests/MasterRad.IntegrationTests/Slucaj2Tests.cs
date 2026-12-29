using System.Net;
using System.Net.Http.Json;
using MasterRad.Api.Models;
using MasterRad.IntegrationTests.Infrastructure;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MasterRad.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public class Slucaj2SqlServerTests(SqlServerFixture fixture) : Slucaj2Tests(fixture)
{
    [Fact]
    public async Task Date_is_stored_once_and_not_left_behind_by_a_rejected_seat()
    {
        var first = await CreateProizvodjacAsync();
        var second = await CreateProizvodjacAsync();

        await AddSedisteAsync(first, "11000", "2020-01-01");
        await AddSedisteAsync(second, "11000", "2020-01-01");
        await PostSedisteAsync(first, "99999", "2021-01-01");

        Assert.Equal(1, await fixture.ScalarAsync("SELECT COUNT(*) FROM Datum;"));
    }
}

[Collection(MongoCollection.Name)]
public class Slucaj2MongoTests(MongoFixture fixture) : Slucaj2Tests(fixture)
{
    [Fact]
    public async Task Seats_are_embedded_and_missing_values_are_omitted()
    {
        var id = await CreateProizvodjacAsync();
        await AddSedisteAsync(id, "11000", "2020-01-01");

        var document = await fixture.Database.GetCollection<BsonDocument>("proizvodjaci")
            .Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();

        Assert.Equal(id, document["_id"].AsInt32);
        Assert.False(document.Contains("telefon"));
        var sediste = Assert.Single(document["sedista"].AsBsonArray).AsBsonDocument;
        Assert.Equal("11000", sediste["pttBroj"].AsString);
        Assert.Equal(new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), sediste["od"].ToUniversalTime());
    }
}

/// <summary>Case 2 (Manufacturer, Place and Date): the same expectations for both databases.</summary>
public abstract class Slucaj2Tests(DatabaseFixture fixture) : IAsyncLifetime
{
    private static readonly Mesto Beograd = new("11000", "Beograd", "BG");
    private static readonly Mesto Cacak = new("32000", "Čačak", "ČA");

    private HttpClient Client => fixture.Client;

    public async Task InitializeAsync()
    {
        await fixture.ClearAsync();
        (await Client.PostAsJsonAsync("mesta", Beograd)).EnsureSuccessStatusCode();
        (await Client.PostAsJsonAsync("mesta", Cacak)).EnsureSuccessStatusCode();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Manufacturer_can_be_created_read_updated_and_deleted()
    {
        var created = await Client.PostAsJsonAsync("proizvodjaci", new
        {
            Naziv = "Слобода",
            SkraceniNaziv = "SL",
            Telefon = "032/123",
            Email = "info@example.com",
            WebSajt = "https://example.com",
            GodinaOsnivanja = 1948,
            Delatnost = "Kućni aparati",
            StatusAktivan = false
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<Proizvodjac>())!.ProizvodjacId;

        var read = await Client.GetFromJsonAsync<ProizvodjacDetails>(created.Headers.Location);
        Assert.Equal(
            new ProizvodjacDetails(id, "Слобода", "SL", "032/123", "info@example.com", "https://example.com",
                1948, "Kućni aparati", false, []) with { Sedista = read!.Sedista },
            read);
        Assert.Empty(read.Sedista);

        // Fields left out of an update lose their value.
        var updated = await Client.PutAsJsonAsync($"proizvodjaci/{id}", new { Naziv = "Sloboda", Telefon = "032/456" });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        read = await GetAsync(id);
        Assert.Equal(
            new ProizvodjacDetails(id, "Sloboda", null, "032/456", null, null, null, null, null, read.Sedista), read);

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"proizvodjaci/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"proizvodjaci/{id}")).StatusCode);
    }

    [Fact]
    public async Task Status_is_active_only_when_left_out_on_create()
    {
        var leftOut = await CreateProizvodjacAsync();
        var response = await Client.PostAsJsonAsync("proizvodjaci", new { Naziv = "X", StatusAktivan = (bool?)null });
        var explicitNull = (await response.Content.ReadFromJsonAsync<Proizvodjac>())!.ProizvodjacId;

        Assert.True((await GetAsync(leftOut)).StatusAktivan);
        Assert.Null((await GetAsync(explicitNull)).StatusAktivan);
    }

    [Fact]
    public async Task Ids_are_assigned_in_order_and_not_reused()
    {
        var first = await CreateProizvodjacAsync();
        var second = await CreateProizvodjacAsync();
        await Client.DeleteAsync($"proizvodjaci/{second}");
        var third = await CreateProizvodjacAsync();

        Assert.True(first < second && second < third);
    }

    [Fact]
    public async Task Seat_history_is_read_with_places_from_oldest_to_newest()
    {
        var id = await CreateProizvodjacAsync();
        var withoutSeats = await CreateProizvodjacAsync();

        // The manufacturer returns to a former place, and has two seats from the same date: the DDL allows both.
        await AddSedisteAsync(id, "11000", "2020-05-01");
        await AddSedisteAsync(id, "32000", "2010-03-15");
        await AddSedisteAsync(id, "11000", "1999-12-31");
        await AddSedisteAsync(id, "32000", "2020-05-01");

        SedisteDetails[] expected =
        [
            new(Beograd, new DateOnly(1999, 12, 31)),
            new(Cacak, new DateOnly(2010, 3, 15)),
            new(Beograd, new DateOnly(2020, 5, 1)),
            new(Cacak, new DateOnly(2020, 5, 1))
        ];
        Assert.Equal(expected, (await GetAsync(id)).Sedista);

        var all = (await Client.GetFromJsonAsync<List<ProizvodjacDetails>>("proizvodjaci"))!;
        Assert.Equal([id, withoutSeats], all.Select(p => p.ProizvodjacId));
        Assert.Equal(expected, all[0].Sedista);
        Assert.Empty(all[1].Sedista);
    }

    [Fact]
    public async Task Same_seat_from_the_same_date_is_rejected()
    {
        var id = await CreateProizvodjacAsync();
        await AddSedisteAsync(id, "11000", "2020-01-01");

        var response = await PostSedisteAsync(id, "11000", "2020-01-01");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Single((await GetAsync(id)).Sedista);
    }

    [Fact]
    public async Task Seat_needs_an_existing_manufacturer_and_place()
    {
        var id = await CreateProizvodjacAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await PostSedisteAsync(id, "99999", "2020-01-01")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostSedisteAsync(id + 1, "11000", "2020-01-01")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostSedisteAsync(id + 1, "99999", "2020-01-01")).StatusCode);
        Assert.Empty((await GetAsync(id)).Sedista);
    }

    [Fact]
    public async Task Seat_needs_a_place_and_a_valid_date()
    {
        var id = await CreateProizvodjacAsync();
        var url = $"proizvodjaci/{id}/sedista";

        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PostAsJsonAsync(url, new { PttBroj = "11000" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PostAsJsonAsync(url, new { Od = "2020-01-01" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostSedisteAsync(id, "11000", "2020-02-30")).StatusCode);
    }

    [Fact]
    public async Task Update_keeps_the_seat_history()
    {
        var id = await CreateProizvodjacAsync();
        await AddSedisteAsync(id, "11000", "2020-01-01");

        await Client.PutAsJsonAsync($"proizvodjaci/{id}", new { Naziv = "Novi naziv" });

        var read = await GetAsync(id);
        Assert.Equal("Novi naziv", read.Naziv);
        Assert.Single(read.Sedista);
    }

    [Fact]
    public async Task Only_the_given_seat_is_deleted()
    {
        var id = await CreateProizvodjacAsync();
        await AddSedisteAsync(id, "11000", "2010-01-01");
        await AddSedisteAsync(id, "11000", "2020-01-01");

        var url = $"proizvodjaci/{id}/sedista/11000/2010-01-01";
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync(url)).StatusCode);
        Assert.Equal(new DateOnly(2020, 1, 1), Assert.Single((await GetAsync(id)).Sedista).Od);
    }

    [Fact]
    public async Task Manufacturer_and_place_cannot_be_deleted_while_a_seat_connects_them()
    {
        var id = await CreateProizvodjacAsync();
        await AddSedisteAsync(id, "11000", "2020-01-01");

        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync($"proizvodjaci/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync("mesta/11000")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await Client.DeleteAsync("mesta?pocetniPttBroj=11000&krajnjiPttBroj=11000")).StatusCode);

        await Client.DeleteAsync($"proizvodjaci/{id}/sedista/11000/2020-01-01");
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"proizvodjaci/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("mesta/11000")).StatusCode);
    }

    [Fact]
    public async Task Missing_manufacturer_returns_not_found()
    {
        var responses = new[]
        {
            await Client.GetAsync("proizvodjaci/999999"),
            await Client.PutAsJsonAsync("proizvodjaci/999999", new { Naziv = "X" }),
            await Client.DeleteAsync("proizvodjaci/999999"),
            await Client.DeleteAsync("proizvodjaci/999999/sedista/11000/2020-01-01")
        };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
    }

    [Fact]
    public async Task Concurrent_requests_get_unique_ids_and_can_share_a_new_date()
    {
        var ids = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => CreateProizvodjacAsync()));
        Assert.Equal(20, ids.Distinct().Count());

        var responses = await Task.WhenAll(ids.Select(id => PostSedisteAsync(id, "11000", "2020-01-01")));
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));

        // The same seat sent many times at once must be recorded exactly once.
        responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => PostSedisteAsync(ids[0], "32000", "2021-01-01")));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(19, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    protected async Task<int> CreateProizvodjacAsync()
    {
        var response = await Client.PostAsJsonAsync("proizvodjaci", new { Naziv = "Proizvođač" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Proizvodjac>())!.ProizvodjacId;
    }

    protected async Task AddSedisteAsync(int id, string pttBroj, string od) =>
        (await PostSedisteAsync(id, pttBroj, od)).EnsureSuccessStatusCode();

    protected Task<HttpResponseMessage> PostSedisteAsync(int id, string pttBroj, string od) =>
        Client.PostAsJsonAsync($"proizvodjaci/{id}/sedista", new { PttBroj = pttBroj, Od = od });

    private async Task<ProizvodjacDetails> GetAsync(int id) =>
        (await Client.GetFromJsonAsync<ProizvodjacDetails>($"proizvodjaci/{id}"))!;
}
