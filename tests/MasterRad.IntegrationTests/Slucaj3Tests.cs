using System.Net;
using System.Net.Http.Json;
using MasterRad.Api.Models;
using MasterRad.IntegrationTests.Infrastructure;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MasterRad.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public class Slucaj3SqlServerTests(SqlServerFixture fixture) : Slucaj3Tests(fixture)
{
    [Fact]
    public async Task Deleting_a_teacher_leaves_no_salaries_behind()
    {
        await CreateNastavnikAsync(Mb);
        await AddPlataAsync(Mb, 1, "2025-01-31", 1000m);

        await DeleteNastavnikAsync(Mb);

        Assert.Equal(0, await fixture.ScalarAsync("SELECT COUNT(*) FROM Plata;"));
    }
}

[Collection(MongoCollection.Name)]
public class Slucaj3MongoTests(MongoFixture fixture) : Slucaj3Tests(fixture)
{
    [Fact]
    public async Task Salaries_are_embedded_with_native_types_and_missing_values_are_omitted()
    {
        await CreateNastavnikAsync(Mb);
        await AddPlataAsync(Mb, 1, "2025-01-31T10:30:00", 1000.5m);
        await AddPlataAsync(Mb, 2, null, null);

        var document = await fixture.Database.GetCollection<BsonDocument>("nastavnici")
            .Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
        var plate = document["plate"].AsBsonArray;

        Assert.Equal(Mb, document["_id"].AsString);
        Assert.Equal(1000.5m, plate[0]["iznos"].AsDecimal);
        Assert.Equal(
            new DateTime(2025, 1, 31, 10, 30, 0, DateTimeKind.Utc), plate[0]["datumIsplate"].ToUniversalTime());
        Assert.Equal(["redniBroj"], plate[1].AsBsonDocument.Names);
    }
}

/// <summary>Case 3 (Teacher and Salary): the same expectations for both databases.</summary>
public abstract class Slucaj3Tests(DatabaseFixture fixture) : IAsyncLifetime
{
    protected const string Mb = "0101970710001";
    private const string OtherMb = "0202970710002";

    private HttpClient Client => fixture.Client;

    public Task InitializeAsync() => fixture.ClearAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Teacher_can_be_created_read_updated_and_deleted()
    {
        var created = await Client.PostAsJsonAsync("nastavnici", new { MaticniBroj = Mb, Ime = "Đorđe", Prezime = "Жикић" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var read = (await Client.GetFromJsonAsync<NastavnikDetails>(created.Headers.Location))!;
        Assert.Equal((Mb, "Đorđe", "Жикић"), (read.MaticniBroj, read.Ime, read.Prezime));
        Assert.Empty(read.Plate);

        // The DDL allows both names to be missing.
        var updated = await Client.PutAsJsonAsync($"nastavnici/{Mb}", new { Ime = "Đura" });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        read = await GetAsync(Mb);
        Assert.Equal(("Đura", null), (read.Ime, read.Prezime));

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteNastavnikAsync(Mb)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"nastavnici/{Mb}")).StatusCode);
    }

    [Fact]
    public async Task Salaries_are_read_in_order_of_their_number()
    {
        await CreateNastavnikAsync(OtherMb);
        await CreateNastavnikAsync(Mb);
        await AddPlataAsync(Mb, 10, "2025-03-31", 3000m);
        await AddPlataAsync(Mb, 2, "2025-02-28T14:15:16", 2000.25m);
        await AddPlataAsync(Mb, 1, null, null);

        PlataDetails[] expected =
        [
            new(1, null, null),
            new(2, new DateTime(2025, 2, 28, 14, 15, 16), 2000.25m),
            new(10, new DateTime(2025, 3, 31), 3000m)
        ];
        Assert.Equal(expected, (await GetAsync(Mb)).Plate);

        var all = (await Client.GetFromJsonAsync<List<NastavnikDetails>>("nastavnici"))!;
        Assert.Equal([Mb, OtherMb], all.Select(n => n.MaticniBroj));
        Assert.Equal(expected, all[0].Plate);
        Assert.Empty(all[1].Plate);
    }

    [Fact]
    public async Task Salary_number_is_unique_only_within_its_teacher()
    {
        await CreateNastavnikAsync(Mb);
        await CreateNastavnikAsync(OtherMb);
        await AddPlataAsync(Mb, 1, "2025-01-31", 1000m);
        await AddPlataAsync(OtherMb, 1, "2025-01-31", 5000m);

        Assert.Equal(HttpStatusCode.Conflict, (await PostPlataAsync(Mb, 1, "2025-02-28", 9999m)).StatusCode);
        Assert.Equal(1000m, Assert.Single((await GetAsync(Mb)).Plate).Iznos);
        Assert.Equal(5000m, Assert.Single((await GetAsync(OtherMb)).Plate).Iznos);
    }

    [Fact]
    public async Task Duplicate_teacher_is_rejected_and_keeps_its_salaries()
    {
        await CreateNastavnikAsync(Mb);
        await AddPlataAsync(Mb, 1, "2025-01-31", 1000m);

        var response = await Client.PostAsJsonAsync("nastavnici", new { MaticniBroj = Mb });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Single((await GetAsync(Mb)).Plate);
    }

    [Fact]
    public async Task Only_the_given_salary_is_updated_or_deleted()
    {
        await CreateNastavnikAsync(Mb);
        await CreateNastavnikAsync(OtherMb);
        await AddPlataAsync(Mb, 1, "2025-01-31", 1000m);
        await AddPlataAsync(Mb, 2, "2025-02-28", 2000m);
        await AddPlataAsync(OtherMb, 2, "2025-02-28", 5000m);

        var updated = await Client.PutAsJsonAsync($"nastavnici/{Mb}/plate/2", new { Iznos = 2500m });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        Assert.Equal(
            [new PlataDetails(1, new DateTime(2025, 1, 31), 1000m), new PlataDetails(2, null, 2500m)],
            (await GetAsync(Mb)).Plate);

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"nastavnici/{Mb}/plate/1")).StatusCode);
        Assert.Equal(2, Assert.Single((await GetAsync(Mb)).Plate).RedniBroj);
        Assert.Equal(5000m, Assert.Single((await GetAsync(OtherMb)).Plate).Iznos);
    }

    [Fact]
    public async Task Teacher_update_keeps_the_salaries()
    {
        await CreateNastavnikAsync(Mb);
        await AddPlataAsync(Mb, 1, "2025-01-31", 1000m);

        await Client.PutAsJsonAsync($"nastavnici/{Mb}", new { Ime = "Novo" });

        var read = await GetAsync(Mb);
        Assert.Equal("Novo", read.Ime);
        Assert.Single(read.Plate);
    }

    [Fact]
    public async Task Deleting_a_teacher_deletes_only_that_teachers_salaries()
    {
        await CreateNastavnikAsync(Mb);
        await CreateNastavnikAsync(OtherMb);
        await AddPlataAsync(Mb, 1, "2025-01-31", 1000m);
        await AddPlataAsync(OtherMb, 1, "2025-01-31", 5000m);

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteNastavnikAsync(Mb)).StatusCode);

        await CreateNastavnikAsync(Mb);
        Assert.Empty((await GetAsync(Mb)).Plate);
        Assert.Single((await GetAsync(OtherMb)).Plate);
    }

    [Fact]
    public async Task Missing_records_return_not_found()
    {
        await CreateNastavnikAsync(Mb);

        var responses = new[]
        {
            await Client.GetAsync("nastavnici/999"),
            await Client.PutAsJsonAsync("nastavnici/999", new { Ime = "X" }),
            await Client.DeleteAsync("nastavnici/999"),
            await PostPlataAsync("999", 1, null, null),
            await Client.PutAsJsonAsync("nastavnici/999/plate/1", new { Iznos = 1m }),
            await Client.DeleteAsync("nastavnici/999/plate/1"),
            await Client.PutAsJsonAsync($"nastavnici/{Mb}/plate/1", new { Iznos = 1m }),
            await Client.DeleteAsync($"nastavnici/{Mb}/plate/1")
        };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
    }

    [Fact]
    public async Task Invalid_salaries_are_rejected()
    {
        await CreateNastavnikAsync(Mb);

        var responses = new[]
        {
            await Client.PostAsJsonAsync($"nastavnici/{Mb}/plate", new { Iznos = 1000m }), // no number
            await PostPlataAsync(Mb, 1, "1752-12-31", 1000m),                              // before DATETIME
            await PostPlataAsync(Mb, 1, "2025-01-31", 922337203685477.5808m)               // above MONEY
        };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Empty((await GetAsync(Mb)).Plate);
    }

    [Theory]
    [InlineData("1753-01-01T00:00:00", "-922337203685477.5808")]
    [InlineData("9999-12-31T23:59:59.997", "922337203685477.5807")]
    public async Task Smallest_and_largest_values_are_kept(string datum, string iznos)
    {
        var amount = decimal.Parse(iznos, System.Globalization.CultureInfo.InvariantCulture);
        await CreateNastavnikAsync(Mb);
        await AddPlataAsync(Mb, 1, datum, amount);

        var plata = Assert.Single((await GetAsync(Mb)).Plate);
        Assert.Equal(DateTime.Parse(datum, System.Globalization.CultureInfo.InvariantCulture), plata.DatumIsplate);
        Assert.Equal(amount, plata.Iznos);
    }

    [Theory]
    [InlineData("2025-01-31T10:30:00", "2025-01-31T10:30:00")]            // no zone: kept as given
    [InlineData("2025-01-31T10:30:00Z", "2025-01-31T10:30:00")]           // UTC: kept, zone dropped
    [InlineData("2025-01-31T00:30:00+01:00", "2025-01-30T23:30:00")]      // other zone: converted to UTC
    [InlineData("2025-01-31T10:30:00.005", "2025-01-31T10:30:00.007")]    // DATETIME steps of 1/300 s
    public async Task Values_have_the_precision_of_their_columns(string sent, string stored)
    {
        await CreateNastavnikAsync(Mb);
        await AddPlataAsync(Mb, 1, sent, 1000.12345m);

        // Compared as raw JSON, so that a different number format or time zone suffix would show up too.
        var json = await Client.GetStringAsync($"nastavnici/{Mb}");
        Assert.Contains($$"""{"redniBroj":1,"datumIsplate":"{{stored}}","iznos":1000.1235}""", json);
    }

    [Fact]
    public async Task Concurrent_salaries_with_the_same_number_are_recorded_once()
    {
        await CreateNastavnikAsync(Mb);

        var responses = await Task.WhenAll(
            Enumerable.Range(1, 20).Select(i => PostPlataAsync(Mb, 1, "2025-01-31", i)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(19, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Single((await GetAsync(Mb)).Plate);
    }

    protected async Task CreateNastavnikAsync(string maticniBroj) =>
        (await Client.PostAsJsonAsync("nastavnici", new { MaticniBroj = maticniBroj, Ime = "Ana", Prezime = "Ilić" }))
            .EnsureSuccessStatusCode();

    protected Task<HttpResponseMessage> DeleteNastavnikAsync(string maticniBroj) =>
        Client.DeleteAsync($"nastavnici/{maticniBroj}");

    protected async Task AddPlataAsync(string maticniBroj, int redniBroj, string? datumIsplate, decimal? iznos) =>
        (await PostPlataAsync(maticniBroj, redniBroj, datumIsplate, iznos)).EnsureSuccessStatusCode();

    private Task<HttpResponseMessage> PostPlataAsync(
        string maticniBroj, int redniBroj, string? datumIsplate, decimal? iznos) =>
        Client.PostAsJsonAsync(
            $"nastavnici/{maticniBroj}/plate",
            new { RedniBroj = redniBroj, DatumIsplate = datumIsplate, Iznos = iznos });

    private async Task<NastavnikDetails> GetAsync(string maticniBroj) =>
        (await Client.GetFromJsonAsync<NastavnikDetails>($"nastavnici/{maticniBroj}"))!;
}
