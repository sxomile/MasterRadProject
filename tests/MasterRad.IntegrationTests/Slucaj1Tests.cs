using System.Net;
using System.Net.Http.Json;
using MasterRad.Api.Dtos;
using MasterRad.Api.Models;
using MasterRad.IntegrationTests.Infrastructure;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MasterRad.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public class Slucaj1SqlServerTests(SqlServerFixture fixture) : Slucaj1Tests(fixture);

[Collection(MongoCollection.Name)]
public class Slucaj1MongoTests(MongoFixture fixture) : Slucaj1Tests(fixture)
{
    [Fact]
    public async Task Student_document_references_places_and_omits_missing_birthplace()
    {
        await CreateMestoAsync(Beograd);
        await CreateStudentAsync(StudentBody(rodnoMesto: null));

        var document = await fixture.Database.GetCollection<BsonDocument>("studenti")
            .Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();

        Assert.Equal(Mb, document["_id"].AsString);
        Assert.Equal("11000", document["pttPrebivaliste"].AsString);
        Assert.False(document.Contains("pttRodnoMesto"));
    }
}

/// <summary>Case 1 (Student and Place): the same expectations for both databases.</summary>
public abstract class Slucaj1Tests(DatabaseFixture fixture) : IAsyncLifetime
{
    protected const string Mb = "0101999710006";
    protected static readonly Mesto Beograd = new("11000", "Beograd", "BG");
    private static readonly Mesto Cacak = new("32000", "Čačak", "ČA");

    private HttpClient Client => fixture.Client;

    public Task InitializeAsync() => fixture.ClearAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Mesto_can_be_created_read_updated_and_deleted()
    {
        var created = await Client.PostAsJsonAsync("mesta", Beograd);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(Beograd, await Client.GetFromJsonAsync<Mesto>(created.Headers.Location));

        var updated = await Client.PutAsJsonAsync("mesta/11000", new { Naziv = "Београд", Skracenica = "BGD" });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        Assert.Equal(new Mesto("11000", "Београд", "BGD"), await Client.GetFromJsonAsync<Mesto>("mesta/11000"));

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("mesta/11000")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync("mesta/11000")).StatusCode);
    }

    [Fact]
    public async Task Mesta_are_listed_by_key()
    {
        await CreateMestoAsync(Cacak);
        await CreateMestoAsync(Beograd);

        Assert.Equal([Beograd, Cacak], await Client.GetFromJsonAsync<List<Mesto>>("mesta"));
    }

    [Fact]
    public async Task Duplicate_keys_are_rejected()
    {
        await CreateMestoAsync(Beograd);
        await CreateStudentAsync(StudentBody());

        Assert.Equal(HttpStatusCode.Conflict, (await Client.PostAsJsonAsync("mesta", Beograd)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Client.PostAsJsonAsync("studenti", StudentBody())).StatusCode);
    }

    [Fact]
    public async Task Missing_records_return_not_found()
    {
        // The places do not exist either: the missing student must take precedence in both databases.
        var responses = new[]
        {
            await Client.GetAsync("mesta/99999"),
            await Client.PutAsJsonAsync("mesta/99999", new { Naziv = "X", Skracenica = "X" }),
            await Client.DeleteAsync("mesta/99999"),
            await Client.GetAsync("studenti/999"),
            await Client.PutAsJsonAsync("studenti/999", StudentBody()),
            await Client.DeleteAsync("studenti/999")
        };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
    }

    [Fact]
    public async Task Student_is_read_with_residence_and_birthplace()
    {
        await CreateMestoAsync(Beograd);
        await CreateMestoAsync(Cacak);

        var created = await Client.PostAsJsonAsync("studenti", StudentBody(rodnoMesto: "32000"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var expected = new StudentDetails(Mb, "2025/0001", "Đorđe", "Жикић", "Ulica 1", Beograd, Cacak);
        Assert.Equal(expected, await Client.GetFromJsonAsync<StudentDetails>(created.Headers.Location));
        Assert.Equal([expected], await Client.GetFromJsonAsync<List<StudentDetails>>("studenti"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Birthplace_is_optional(string? rodnoMesto)
    {
        await CreateMestoAsync(Beograd);
        await CreateStudentAsync(StudentBody(rodnoMesto: rodnoMesto));

        var student = await GetStudentAsync();
        Assert.Equal(Beograd, student.Prebivaliste);
        Assert.Null(student.RodnoMesto);
    }

    [Fact]
    public async Task Residence_is_mandatory()
    {
        await CreateMestoAsync(Beograd);

        var response = await Client.PostAsJsonAsync("studenti", StudentBody(prebivaliste: null, rodnoMesto: "11000"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("99999", null)]
    [InlineData("11000", "99999")]
    public async Task Student_must_refer_to_existing_places(string prebivaliste, string? rodnoMesto)
    {
        await CreateMestoAsync(Beograd);
        var invalid = StudentBody(prebivaliste, rodnoMesto);

        Assert.Equal(HttpStatusCode.Conflict, (await Client.PostAsJsonAsync("studenti", invalid)).StatusCode);
        Assert.Empty((await Client.GetFromJsonAsync<List<StudentDetails>>("studenti"))!);

        await CreateStudentAsync(StudentBody());
        Assert.Equal(HttpStatusCode.Conflict, (await Client.PutAsJsonAsync($"studenti/{Mb}", invalid)).StatusCode);
        Assert.Equal(Beograd, (await GetStudentAsync()).Prebivaliste);
    }

    [Fact]
    public async Task Student_update_can_change_residence_and_remove_birthplace()
    {
        await CreateMestoAsync(Beograd);
        await CreateMestoAsync(Cacak);
        await CreateStudentAsync(StudentBody(rodnoMesto: "11000"));

        var response = await Client.PutAsJsonAsync($"studenti/{Mb}", StudentBody(prebivaliste: "32000"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var student = await GetStudentAsync();
        Assert.Equal(Cacak, student.Prebivaliste);
        Assert.Null(student.RodnoMesto);
    }

    [Fact]
    public async Task Renamed_place_is_visible_on_its_students()
    {
        await CreateMestoAsync(Beograd);
        await CreateStudentAsync(StudentBody());

        await Client.PutAsJsonAsync("mesta/11000", new { Naziv = "Beograd (Vračar)", Skracenica = "BG" });

        Assert.Equal("Beograd (Vračar)", (await GetStudentAsync()).Prebivaliste.Naziv);
    }

    [Fact]
    public async Task Place_in_use_cannot_be_deleted_until_the_student_is()
    {
        await CreateMestoAsync(Beograd);
        await CreateMestoAsync(Cacak);
        await CreateStudentAsync(StudentBody(rodnoMesto: "32000"));

        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync("mesta/11000")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync("mesta/32000")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"studenti/{Mb}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("mesta/11000")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("mesta/32000")).StatusCode);
    }

    [Fact]
    public async Task Mesta_are_deleted_by_range_with_both_ends_included()
    {
        foreach (var pttBroj in new[] { "GEN0000001", "GEN0000002", "GEN0000003", "GEN0000004" })
        {
            await CreateMestoAsync(new Mesto(pttBroj, "Mesto", "M"));
        }

        await CreateMestoAsync(Beograd);

        Assert.Equal(2, await DeleteMestaAsync("GEN0000002", "GEN0000003"));
        Assert.Equal(
            ["11000", "GEN0000001", "GEN0000004"],
            (await Client.GetFromJsonAsync<List<Mesto>>("mesta"))!.Select(m => m.PttBroj));
        Assert.Equal(0, await DeleteMestaAsync("GEN0000002", "GEN0000003"));
        Assert.Equal(0, await DeleteMestaAsync("GEN0000004", "GEN0000001"));
    }

    [Theory]
    [InlineData("11000", "20000")] // residence
    [InlineData("30000", "32000")] // birthplace
    public async Task No_place_in_a_range_is_deleted_if_one_is_in_use(string first, string last)
    {
        await CreateMestoAsync(Beograd);
        await CreateMestoAsync(new Mesto("18000", "Niš", "NI"));
        await CreateMestoAsync(new Mesto("31000", "Užice", "UE"));
        await CreateMestoAsync(Cacak);
        await CreateStudentAsync(StudentBody(rodnoMesto: "32000"));

        var response = await Client.DeleteAsync($"mesta?pocetniPttBroj={first}&krajnjiPttBroj={last}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(4, (await Client.GetFromJsonAsync<List<Mesto>>("mesta"))!.Count);

        // The student uses only the places outside this range.
        Assert.Equal(2, await DeleteMestaAsync("18000", "31000"));
    }

    [Fact]
    public async Task Range_without_both_ends_is_rejected()
    {
        await CreateMestoAsync(Beograd);

        Assert.Equal(HttpStatusCode.BadRequest, (await Client.DeleteAsync("mesta")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.DeleteAsync("mesta?pocetniPttBroj=1")).StatusCode);
        Assert.Single((await Client.GetFromJsonAsync<List<Mesto>>("mesta"))!);
    }

    [Fact]
    public async Task Field_length_is_limited_by_column_size_in_bytes()
    {
        // VARCHAR(5) holds "ČĆa" (5 bytes in UTF-8), but not "ČĆŽ" (6 bytes).
        var fits = await Client.PostAsJsonAsync("mesta", new Mesto("1", new string('a', 100), "ČĆa"));
        var tooLong = await Client.PostAsJsonAsync("mesta", new Mesto("2", "Mesto", "ČĆŽ"));

        Assert.Equal(HttpStatusCode.Created, fits.StatusCode);
        Assert.Equal("ČĆa", (await Client.GetFromJsonAsync<Mesto>("mesta/1"))!.Skracenica);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task Overlong_key_does_not_match_a_shorter_one()
    {
        await CreateMestoAsync(Beograd);
        await CreateStudentAsync(StudentBody());

        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"studenti/{Mb}0")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync($"studenti/{Mb}0")).StatusCode);
    }

    [Fact]
    public async Task Surrounding_spaces_in_keys_are_ignored()
    {
        await CreateMestoAsync(Beograd with { PttBroj = "11000 " });
        await CreateStudentAsync(StudentBody(prebivaliste: "11000 "));

        Assert.Equal(Beograd, (await GetStudentAsync()).Prebivaliste);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("mesta/11000%20")).StatusCode);
    }

    private async Task<long> DeleteMestaAsync(string first, string last) =>
        (await Client.DeleteFromJsonAsync<BrisanjeResponse>(
            $"mesta?pocetniPttBroj={first}&krajnjiPttBroj={last}"))!.Obrisano;

    protected async Task CreateMestoAsync(Mesto mesto) =>
        (await Client.PostAsJsonAsync("mesta", mesto)).EnsureSuccessStatusCode();

    protected async Task CreateStudentAsync(object body) =>
        (await Client.PostAsJsonAsync("studenti", body)).EnsureSuccessStatusCode();

    private async Task<StudentDetails> GetStudentAsync() =>
        (await Client.GetFromJsonAsync<StudentDetails>($"studenti/{Mb}"))!;

    protected static object StudentBody(string? prebivaliste = "11000", string? rodnoMesto = null) => new
    {
        Mb,
        BrojIndeksa = "2025/0001",
        Ime = "Đorđe",
        Prezime = "Жикић",
        Adresa = "Ulica 1",
        PttBrojPrebivaliste = prebivaliste,
        PttBrojRodnoMesto = rodnoMesto
    };
}
