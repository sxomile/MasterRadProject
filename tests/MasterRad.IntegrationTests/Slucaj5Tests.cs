using System.Net;
using System.Net.Http.Json;
using MasterRad.Api.Models;
using MasterRad.IntegrationTests.Infrastructure;

namespace MasterRad.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public class Slucaj5SqlServerTests(SqlServerFixture fixture) : Slucaj5Tests(fixture);

[Collection(MongoCollection.Name)]
public class Slucaj5MongoTests(MongoFixture fixture) : Slucaj5Tests(fixture);

/// <summary>Case 5 (Employee and Supervisor): the same expectations for both databases.</summary>
public abstract class Slucaj5Tests(DatabaseFixture fixture) : IAsyncLifetime
{
    private static readonly Zaposleni Ana = new(1, "Ана", "Đorđević", 1); // supervises herself
    private static readonly Zaposleni Marko = new(2, "Marko", "Ilić", 1);
    private static readonly Zaposleni Vera = new(3, "Vera", "Savić", 2);

    private HttpClient Client => fixture.Client;

    public Task InitializeAsync() => fixture.ClearAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Employees_are_read_with_their_supervisor()
    {
        var created = await Client.PostAsJsonAsync("zaposleni", Ana);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(Details(Ana, Ana), await Client.GetFromJsonAsync<ZaposleniDetails>(created.Headers.Location));

        await CreateAsync(Marko, Vera);

        Assert.Equal(
            [Details(Ana, Ana), Details(Marko, Ana), Details(Vera, Marko)],
            await Client.GetFromJsonAsync<List<ZaposleniDetails>>("zaposleni"));
    }

    [Fact]
    public async Task Supervisor_is_mandatory_and_must_exist()
    {
        var withoutSupervisor = await Client.PostAsJsonAsync("zaposleni", new { Sifra = 1, Ime = "A", Prezime = "B" });
        var missingSupervisor = await Client.PostAsJsonAsync("zaposleni", Marko);

        Assert.Equal(HttpStatusCode.BadRequest, withoutSupervisor.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, missingSupervisor.StatusCode);
        Assert.Empty((await Client.GetFromJsonAsync<List<ZaposleniDetails>>("zaposleni"))!);
    }

    [Fact]
    public async Task Employee_can_be_updated_and_moved_to_another_supervisor()
    {
        await CreateAsync(Ana, Marko, Vera);
        var changed = Vera with { Prezime = "Савић", NadredjeniSifra = 1 };

        Assert.Equal(HttpStatusCode.NoContent, (await PutAsync(changed)).StatusCode);
        Assert.Equal(Details(changed, Ana), await GetAsync(3));

        Assert.Equal(HttpStatusCode.Conflict, (await PutAsync(Vera with { NadredjeniSifra = 99 })).StatusCode);
        Assert.Equal(Details(changed, Ana), await GetAsync(3));

        var own = changed with { NadredjeniSifra = 3 };
        Assert.Equal(HttpStatusCode.NoContent, (await PutAsync(own)).StatusCode);
        Assert.Equal(Details(own, own), await GetAsync(3));
    }

    [Fact]
    public async Task Two_employees_can_supervise_each_other_because_the_ddl_allows_it()
    {
        await CreateAsync(Ana, Marko);
        var ana = Ana with { NadredjeniSifra = 2 };

        Assert.Equal(HttpStatusCode.NoContent, (await PutAsync(ana)).StatusCode);
        Assert.Equal(Details(ana, Marko), await GetAsync(1));
        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync("zaposleni/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync("zaposleni/2")).StatusCode);
    }

    [Fact]
    public async Task Employee_can_be_deleted_only_when_no_one_else_reports_to_them()
    {
        await CreateAsync(Ana, Marko);

        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync("zaposleni/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("zaposleni/2")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("zaposleni/1")).StatusCode);
    }

    [Fact]
    public async Task Duplicate_key_is_rejected()
    {
        await CreateAsync(Ana);

        Assert.Equal(HttpStatusCode.Conflict, (await Client.PostAsJsonAsync("zaposleni", Ana)).StatusCode);
    }

    [Fact]
    public async Task Missing_employee_returns_not_found()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync("zaposleni/9")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync("zaposleni/9")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(Ana with { Sifra = 9, NadredjeniSifra = 9 })).StatusCode);

        // The supervisor is missing too: the missing employee must take precedence in both databases.
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(Ana with { Sifra = 9, NadredjeniSifra = 8 })).StatusCode);
    }

    [Fact]
    public async Task Names_are_limited_by_characters_because_the_columns_are_nvarchar()
    {
        var longest = Ana with { Ime = new string('Ж', 100) };
        await CreateAsync(longest);
        var tooLong = await Client.PostAsJsonAsync("zaposleni", Marko with { Ime = new string('a', 101) });

        Assert.Equal(longest.Ime, (await GetAsync(1)).Ime);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    private static ZaposleniDetails Details(Zaposleni zaposleni, Zaposleni nadredjeni) => new(
        zaposleni.Sifra, zaposleni.Ime, zaposleni.Prezime,
        new Nadredjeni(nadredjeni.Sifra, nadredjeni.Ime, nadredjeni.Prezime));

    private async Task CreateAsync(params Zaposleni[] zaposleni)
    {
        foreach (var z in zaposleni)
        {
            (await Client.PostAsJsonAsync("zaposleni", z)).EnsureSuccessStatusCode();
        }
    }

    private Task<HttpResponseMessage> PutAsync(Zaposleni zaposleni) =>
        Client.PutAsJsonAsync($"zaposleni/{zaposleni.Sifra}", zaposleni);

    private async Task<ZaposleniDetails> GetAsync(int sifra) =>
        (await Client.GetFromJsonAsync<ZaposleniDetails>($"zaposleni/{sifra}"))!;
}
