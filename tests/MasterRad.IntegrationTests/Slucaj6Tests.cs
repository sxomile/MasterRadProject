using System.Net;
using System.Net.Http.Json;
using MasterRad.Api.Models;
using MasterRad.IntegrationTests.Infrastructure;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MasterRad.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public class Slucaj6SqlServerTests(SqlServerFixture fixture) : Slucaj6Tests(fixture)
{
    [Fact]
    public async Task Every_product_has_exactly_one_subtype_row()
    {
        await CreateAsync(Tocak, Bicikl);
        Assert.Equal((1, 1), await SubtypeRowsAsync());

        // A rejected insert of the other type must not add a second subtype row.
        await Client.PostAsJsonAsync("proizvodi", Tocak with { Vrsta = "S", Tezina = null, Cena = null });
        await Client.PostAsJsonAsync("proizvodi", Bicikl with { Vrsta = "D", Tezina = 1, Cena = 1 });
        Assert.Equal((1, 1), await SubtypeRowsAsync());

        await Client.DeleteAsync("proizvodi/1");
        await Client.DeleteAsync("proizvodi/10");
        Assert.Equal((0, 0), await SubtypeRowsAsync());
    }

    private async Task<(int Deo, int Sklop)> SubtypeRowsAsync() => (
        (int)(await fixture.ScalarAsync("SELECT COUNT(*) FROM Deo;"))!,
        (int)(await fixture.ScalarAsync("SELECT COUNT(*) FROM Sklop;"))!);
}

[Collection(MongoCollection.Name)]
public class Slucaj6MongoTests(MongoFixture fixture) : Slucaj6Tests(fixture)
{
    private IMongoCollection<BsonDocument> Proizvodi => fixture.Database.GetCollection<BsonDocument>("proizvodi");

    [Fact]
    public async Task Each_type_has_only_its_own_fields()
    {
        await CreateAsync(Tocak, Bicikl);
        await AddStavkaAsync(10, 1, 2);

        var documents = await Proizvodi.Find(FilterDefinition<BsonDocument>.Empty).SortBy(d => d["_id"]).ToListAsync();

        Assert.Equal(["_id", "naziv", "vrsta", "tezina", "cena"], documents[0].Names);
        Assert.Equal(["_id", "naziv", "vrsta", "stavke"], documents[1].Names);
        Assert.Equal(
            new BsonDocument { ["proizvodSifra"] = 1, ["kolicina"] = 2 },
            Assert.Single(documents[1]["stavke"].AsBsonArray));
    }

    [Theory]
    [InlineData("{ vrsta: 'D', tezina: NumberDecimal('1'), cena: NumberDecimal('1') }", true)]
    [InlineData("{ vrsta: 'S', stavke: [] }", true)]
    [InlineData("{ vrsta: 'S', stavke: [{ proizvodSifra: 1, kolicina: 1 }] }", true)]
    [InlineData("{ vrsta: 'S', stavke: [{ proizvodSifra: 1, kolicina: 0 }] }", false)]
    [InlineData("{ vrsta: 'D', tezina: NumberDecimal('1') }", false)]
    [InlineData("{ vrsta: 'D', tezina: NumberDecimal('1'), cena: NumberDecimal('1'), stavke: [] }", false)]
    [InlineData("{ vrsta: 'S', stavke: [], cena: NumberDecimal('1') }", false)]
    [InlineData("{ vrsta: 'S' }", false)]
    [InlineData("{ vrsta: 'X', stavke: [] }", false)]
    [InlineData("{ stavke: [] }", false)]
    public async Task Validator_allows_exactly_one_type_without_the_api(string json, bool accepted)
    {
        var exception = await Record.ExceptionAsync(() => Proizvodi.InsertOneAsync(BsonDocument.Parse(json)));

        Assert.Equal(accepted, exception is null);
        if (!accepted)
        {
            Assert.Equal(121, Assert.IsType<MongoWriteException>(exception).WriteError.Code); // DocumentValidationFailure
        }
    }
}

/// <summary>Case 6 (Product, Part and Assembly): the same expectations for both databases.</summary>
public abstract class Slucaj6Tests(DatabaseFixture fixture) : IAsyncLifetime
{
    protected static readonly Proizvod Tocak = new(1, "Точак", "D", 1.25m, 3000m);
    private static readonly Proizvod Ram = new(2, "Ram", "D", 7m, 15000.5m);
    protected static readonly Proizvod Bicikl = new(10, "Bicikl", "S", null, null);
    private static readonly Proizvod Tandem = new(11, "Tandem", "S", null, null);

    protected HttpClient Client => fixture.Client;

    public Task InitializeAsync() => fixture.ClearAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Part_and_assembly_can_be_created_read_updated_and_deleted()
    {
        var part = await Client.PostAsJsonAsync("proizvodi", Tocak);
        var assembly = await Client.PostAsJsonAsync("proizvodi", Bicikl);
        Assert.Equal(HttpStatusCode.Created, part.StatusCode);
        Assert.Equal(HttpStatusCode.Created, assembly.StatusCode);

        var readPart = (await Client.GetFromJsonAsync<ProizvodDetails>(part.Headers.Location))!;
        var readAssembly = (await Client.GetFromJsonAsync<ProizvodDetails>(assembly.Headers.Location))!;
        Assert.Equal(new ProizvodDetails(1, "Точак", "D", 1.25m, 3000m, null), readPart);
        Assert.Equal((10, "Bicikl", "S"), (readAssembly.Sifra, readAssembly.Naziv, readAssembly.Vrsta));
        Assert.Null(readAssembly.Tezina);
        Assert.Null(readAssembly.Cena);
        Assert.Empty(readAssembly.Stavke!);

        await PutAsync(Tocak with { Naziv = "Točak", Tezina = 2m, Cena = 3500m });
        await PutAsync(Bicikl with { Naziv = "Бицикл" });
        Assert.Equal(new ProizvodDetails(1, "Točak", "D", 2m, 3500m, null), await GetAsync(1));
        Assert.Equal("Бицикл", (await GetAsync(10)).Naziv);

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("proizvodi/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("proizvodi/10")).StatusCode);
        Assert.Empty((await Client.GetFromJsonAsync<List<ProizvodDetails>>("proizvodi"))!);
    }

    [Theory]
    [InlineData("D", null, null)]
    [InlineData("D", 1.0, null)]
    [InlineData("D", null, 1.0)]
    [InlineData("S", 1.0, null)]
    [InlineData("S", null, 1.0)]
    [InlineData("X", null, null)]
    [InlineData(null, 1.0, 1.0)]
    [InlineData("D", 100000000.0, 1.0)] // above DECIMAL(10,2)
    public async Task Invalid_combination_of_type_and_attributes_is_rejected(string? vrsta, double? tezina, double? cena)
    {
        var response = await Client.PostAsJsonAsync(
            "proizvodi", new { Sifra = 1, Naziv = "X", Vrsta = vrsta, Tezina = tezina, Cena = cena });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync("proizvodi/1")).StatusCode);
    }

    [Fact]
    public async Task Type_cannot_be_changed()
    {
        await CreateAsync(Tocak, Bicikl);

        var toAssembly = await PutAsync(Tocak with { Naziv = "X", Vrsta = "S", Tezina = null, Cena = null });
        var toPart = await PutAsync(Bicikl with { Naziv = "X", Vrsta = "D", Tezina = 1m, Cena = 1m });

        Assert.Equal(HttpStatusCode.Conflict, toAssembly.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, toPart.StatusCode);
        Assert.Equal("Точак", (await GetAsync(1)).Naziv);
        Assert.Equal("Bicikl", (await GetAsync(10)).Naziv);
    }

    [Fact]
    public async Task Duplicate_key_is_rejected_even_for_the_other_type()
    {
        await CreateAsync(Tocak);

        Assert.Equal(HttpStatusCode.Conflict, (await Client.PostAsJsonAsync("proizvodi", Tocak)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Conflict, (await Client.PostAsJsonAsync("proizvodi", Bicikl with { Sifra = 1 })).StatusCode);
        Assert.Equal("D", (await GetAsync(1)).Vrsta);
    }

    [Fact]
    public async Task Products_can_be_shared_by_assemblies_and_assemblies_can_be_nested()
    {
        await CreateAsync(Tandem, Bicikl, Ram, Tocak);
        await AddStavkaAsync(10, 2, 1);
        await AddStavkaAsync(10, 1, 2);
        await AddStavkaAsync(11, 10, 1);
        await AddStavkaAsync(11, 1, 3);

        StavkaDetails[] bicikl = [new(1, "Точак", "D", 2), new(2, "Ram", "D", 1)];
        StavkaDetails[] tandem = [new(1, "Точак", "D", 3), new(10, "Bicikl", "S", 1)];

        Assert.Equal(bicikl, (await GetAsync(10)).Stavke);
        Assert.Equal(tandem, (await GetAsync(11)).Stavke);

        var all = (await Client.GetFromJsonAsync<List<ProizvodDetails>>("proizvodi"))!;
        Assert.Equal([1, 2, 10, 11], all.Select(p => p.Sifra));
        Assert.Null(all[0].Stavke);
        Assert.Equal(bicikl, all[2].Stavke);
        Assert.Equal(tandem, all[3].Stavke);
    }

    [Fact]
    public async Task Component_quantity_can_be_changed_and_component_removed()
    {
        await CreateAsync(Tocak, Ram, Bicikl);
        await AddStavkaAsync(10, 1, 2);
        await AddStavkaAsync(10, 2, 1);

        var updated = await Client.PutAsJsonAsync("proizvodi/10/stavke/2", new { Kolicina = 5 });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        Assert.Equal(
            [new StavkaDetails(1, "Точак", "D", 2), new StavkaDetails(2, "Ram", "D", 5)], (await GetAsync(10)).Stavke);

        await PutAsync(Bicikl with { Naziv = "Novi naziv" });
        Assert.Equal(2, (await GetAsync(10)).Stavke!.Count);

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("proizvodi/10/stavke/1")).StatusCode);
        Assert.Equal(2, Assert.Single((await GetAsync(10)).Stavke!).ProizvodSifra);
    }

    [Fact]
    public async Task Invalid_components_are_rejected()
    {
        await CreateAsync(Tocak, Ram, Bicikl);
        await AddStavkaAsync(10, 1, 2);

        Assert.Equal(HttpStatusCode.Conflict, (await PostStavkaAsync(10, 1, 9)).StatusCode);    // already in it
        Assert.Equal(HttpStatusCode.Conflict, (await PostStavkaAsync(10, 99, 1)).StatusCode);   // no such component
        Assert.Equal(HttpStatusCode.Conflict, (await PostStavkaAsync(1, 2, 1)).StatusCode);     // a part has none
        Assert.Equal(HttpStatusCode.Conflict, (await PostStavkaAsync(10, 10, 1)).StatusCode);   // contains itself
        Assert.Equal(HttpStatusCode.NotFound, (await PostStavkaAsync(99, 1, 1)).StatusCode);    // no such assembly
        Assert.Equal(HttpStatusCode.NotFound, (await PostStavkaAsync(99, 98, 1)).StatusCode);   // neither exists
        Assert.Equal(HttpStatusCode.BadRequest, (await PostStavkaAsync(10, 2, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostStavkaAsync(10, 2, -1)).StatusCode);

        Assert.Equal(new StavkaDetails(1, "Точак", "D", 2), Assert.Single((await GetAsync(10)).Stavke!));
    }

    [Fact]
    public async Task Product_cannot_be_deleted_while_it_is_or_has_a_component()
    {
        await CreateAsync(Tocak, Bicikl);
        await AddStavkaAsync(10, 1, 2);

        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync("proizvodi/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync("proizvodi/10")).StatusCode);
        Assert.Single((await GetAsync(10)).Stavke!);

        await Client.DeleteAsync("proizvodi/10/stavke/1");
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("proizvodi/10")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("proizvodi/1")).StatusCode);
    }

    [Fact]
    public async Task Missing_records_return_not_found()
    {
        await CreateAsync(Tocak, Bicikl);

        var responses = new[]
        {
            await Client.GetAsync("proizvodi/99"),
            await PutAsync(Tocak with { Sifra = 99 }),
            await Client.DeleteAsync("proizvodi/99"),
            await Client.PutAsJsonAsync("proizvodi/10/stavke/1", new { Kolicina = 1 }),
            await Client.DeleteAsync("proizvodi/10/stavke/1"),
            await Client.PutAsJsonAsync("proizvodi/1/stavke/10", new { Kolicina = 1 }), // a part
            await Client.DeleteAsync("proizvodi/1/stavke/10"),
            await Client.DeleteAsync("proizvodi/99/stavke/1")
        };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
    }

    [Fact]
    public async Task Weight_and_price_have_two_decimals()
    {
        await CreateAsync(Tocak with { Naziv = "X", Tezina = 1.005m, Cena = 99999999.99m });

        // Compared as raw JSON, so that a different number format would show up too.
        Assert.Equal(
            """{"sifra":1,"naziv":"X","vrsta":"D","tezina":1.01,"cena":99999999.99,"stavke":null}""",
            await Client.GetStringAsync("proizvodi/1"));
    }

    [Fact]
    public async Task Same_component_added_concurrently_is_recorded_once()
    {
        await CreateAsync(Tocak, Bicikl);

        var responses = await Task.WhenAll(Enumerable.Range(1, 20).Select(i => PostStavkaAsync(10, 1, i)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(19, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Single((await GetAsync(10)).Stavke!);
    }

    protected async Task CreateAsync(params Proizvod[] proizvodi)
    {
        foreach (var proizvod in proizvodi)
        {
            (await Client.PostAsJsonAsync("proizvodi", proizvod)).EnsureSuccessStatusCode();
        }
    }

    protected async Task AddStavkaAsync(int sklopSifra, int proizvodSifra, int kolicina) =>
        (await PostStavkaAsync(sklopSifra, proizvodSifra, kolicina)).EnsureSuccessStatusCode();

    private Task<HttpResponseMessage> PostStavkaAsync(int sklopSifra, int proizvodSifra, int kolicina) =>
        Client.PostAsJsonAsync(
            $"proizvodi/{sklopSifra}/stavke", new { ProizvodSifra = proizvodSifra, Kolicina = kolicina });

    private Task<HttpResponseMessage> PutAsync(Proizvod proizvod) =>
        Client.PutAsJsonAsync($"proizvodi/{proizvod.Sifra}", proizvod);

    private async Task<ProizvodDetails> GetAsync(int sifra) =>
        (await Client.GetFromJsonAsync<ProizvodDetails>($"proizvodi/{sifra}"))!;
}
