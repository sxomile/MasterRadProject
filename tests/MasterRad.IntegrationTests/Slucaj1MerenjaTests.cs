using System.Net;
using System.Net.Http.Json;
using MasterRad.Api.Dtos;
using MasterRad.Api.Models;
using MasterRad.Api.Testing;
using MasterRad.IntegrationTests.Infrastructure;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MasterRad.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public class Slucaj1MerenjaSqlServerTests(SqlServerFixture fixture) : Slucaj1MerenjaTests(fixture)
{
    protected override string LogicalReadsUnit => "8 KB pages";

    [Fact]
    public async Task Foreign_keys_stay_trusted_after_bulk_loading()
    {
        await GenerateAsync();

        Assert.Equal(0, await fixture.ScalarAsync(
            "SELECT COUNT(*) FROM sys.foreign_keys WHERE is_not_trusted = 1 OR is_disabled = 1;"));
    }

    [Fact]
    public async Task Search_by_key_reads_fewer_pages_than_a_scan()
    {
        await GenerateAsync();

        var byKey = await GetAsync<Student>($"test1-po-mb?mb={Mb(1)}");
        var scan = await GetAsync<Student>("test2-po-prebivalistu?pttBroj=GEN0000001");

        Assert.InRange(byKey.Metrics.LogicalReads, 1, 4);
        Assert.True(scan.Metrics.LogicalReads > byKey.Metrics.LogicalReads);
    }
}

[Collection(MongoCollection.Name)]
public class Slucaj1MerenjaMongoTests(MongoFixture fixture) : Slucaj1MerenjaTests(fixture)
{
    protected override string LogicalReadsUnit => "documents examined";

    [Fact]
    public async Task Documents_examined_are_exact()
    {
        await GenerateAsync();

        var byKey = await GetAsync<Student>($"test1-po-mb?mb={Mb(1)}");
        var scan = await GetAsync<Student>("test2-po-prebivalistu?pttBroj=GEN0000001");
        var join = await GetAsync<StudentSaMestima>("test3-sa-mestima?prikazi=1000");

        Assert.Equal(1, byKey.Metrics.LogicalReads);
        Assert.Equal(Studenti, scan.Metrics.LogicalReads);

        // Every student, every residence, and every known birthplace, over several batches of results.
        Assert.Equal(
            Studenti + Studenti + join.Rows.Count(s => s.MestoRodjenja is not null), join.Metrics.LogicalReads);
    }

    [Fact]
    public async Task Measuring_leaves_no_trace_in_the_database()
    {
        await GenerateAsync();
        await GetAsync<Student>($"test1-po-mb?mb={Mb(1)}");
        await Client.PostAsJsonAsync("slucaj1/test4-unos", new { BrojStudenata = 5 });

        var status = await fixture.Database.RunCommandAsync<BsonDocument>(new BsonDocument("profile", -1));
        var collections = await (await fixture.Database.ListCollectionNamesAsync()).ToListAsync();

        Assert.Equal(0, status["was"].ToInt32());
        Assert.False(status.Contains("filter"));
        Assert.DoesNotContain("system.profile", collections);
        Assert.DoesNotContain("studentiZaUnos", collections);
    }
}

public class Slucaj1GeneratorTests
{
    [Fact]
    public void Same_arguments_give_the_same_records()
    {
        Assert.Equal(
            Slucaj1Generator.GenerateStudenti(1, 1000, 50), Slucaj1Generator.GenerateStudenti(1, 1000, 50));
        Assert.Equal(Slucaj1Generator.GenerateMesta(50), Slucaj1Generator.GenerateMesta(50));
    }
}

/// <summary>Generated data and measured queries for Case 1: the same expectations for both databases.</summary>
public abstract class Slucaj1MerenjaTests(DatabaseFixture fixture) : IAsyncLifetime
{
    protected const int Studenti = 1000;
    private const int Mesta = 20;

    private static readonly List<Student> Generated =
        Slucaj1Generator.GenerateStudenti(1, Studenti, Mesta).ToList();

    protected HttpClient Client => fixture.Client;

    protected abstract string LogicalReadsUnit { get; }

    protected static string Mb(long number) => Slucaj1Generator.Mb(number);

    public Task InitializeAsync() => fixture.ClearAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Generated_data_is_deleted_and_other_records_stay()
    {
        await Client.PostAsJsonAsync("mesta", new Mesto("11000", "Beograd", "BG"));
        await Client.PostAsJsonAsync("studenti", OwnStudent("11000"));

        var created = await GenerateAsync();
        Assert.Equal((Studenti, Mesta), (created.BrojStudenata, created.BrojMesta));
        Assert.Equal(Studenti + 1, await CountAsync("studenti"));
        Assert.Equal(Mesta + 1, await CountAsync("mesta"));

        var deleted = await Client.DeleteFromJsonAsync<PodaciResponse>("slucaj1/podaci");
        Assert.Equal((Studenti, Mesta), (deleted!.BrojStudenata, deleted.BrojMesta));
        Assert.Equal(1, await CountAsync("studenti"));
        Assert.Equal(1, await CountAsync("mesta"));

        deleted = await Client.DeleteFromJsonAsync<PodaciResponse>("slucaj1/podaci");
        Assert.Equal((0, 0), (deleted!.BrojStudenata, deleted.BrojMesta));
    }

    [Fact]
    public async Task Data_cannot_be_generated_twice()
    {
        await GenerateAsync();

        var response = await Client.PostAsJsonAsync("slucaj1/podaci", new { BrojStudenata = 5, BrojMesta = 5 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(Studenti, await CountAsync("studenti"));
    }

    [Fact]
    public async Task Generated_data_is_kept_while_an_own_student_uses_a_generated_place()
    {
        await GenerateAsync();
        await Client.PostAsJsonAsync("studenti", OwnStudent("GEN0000001"));

        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync("slucaj1/podaci")).StatusCode);
        Assert.Equal(Studenti + 1, await CountAsync("studenti"));
    }

    [Fact]
    public async Task Test1_finds_one_student_by_mb()
    {
        await GenerateAsync();

        var found = await GetAsync<Student>($"test1-po-mb?mb={Mb(500)}");
        var missing = await GetAsync<Student>("test1-po-mb?mb=123");

        Assert.Equal(1, found.RowCount);
        Assert.Equal(Generated[499], Assert.Single(found.Rows));
        AssertMetrics(found.Metrics);
        Assert.Equal(0, missing.RowCount);
    }

    [Fact]
    public async Task Test2_finds_students_by_residence_and_limits_only_the_shown_rows()
    {
        await GenerateAsync();
        var expected = Generated.Where(s => s.PttBrojPrebivaliste == "GEN0000003").ToList();

        var all = await GetAsync<Student>("test2-po-prebivalistu?pttBroj=GEN0000003&prikazi=1000");
        var some = await GetAsync<Student>("test2-po-prebivalistu?pttBroj=GEN0000003&prikazi=5");

        Assert.Equal(expected, all.Rows.OrderBy(s => s.Mb));
        Assert.Equal(expected.Count, all.RowCount);
        Assert.Equal(expected.Count, some.RowCount);
        Assert.Equal(5, some.Rows.Count);
        Assert.Equal(all.Metrics.LogicalReads, some.Metrics.LogicalReads);
        AssertMetrics(all.Metrics);
    }

    [Fact]
    public async Task Test3_lists_students_with_both_places()
    {
        await GenerateAsync();
        var mesta = Slucaj1Generator.GenerateMesta(Mesta).ToDictionary(m => m.PttBroj, m => m.Naziv);

        var result = await GetAsync<StudentSaMestima>("test3-sa-mestima?prikazi=1000");

        Assert.Equal(Studenti, result.RowCount);
        Assert.Equal(
            Generated.Select(s => new StudentSaMestima(
                s.Mb, s.Ime, s.Prezime, mesta[s.PttBrojPrebivaliste],
                s.PttBrojRodnoMesto is null ? null : mesta[s.PttBrojRodnoMesto])),
            result.Rows.OrderBy(s => s.Mb));
        AssertMetrics(result.Metrics);
    }

    [Fact]
    public async Task Tests_4_5_and_6_insert_change_and_delete_the_same_batch()
    {
        await GenerateAsync();
        var (first, last) = (Mb(Studenti + 1), Mb(Studenti + 100));

        var inserted = await ReadAsync(await Client.PostAsJsonAsync("slucaj1/test4-unos", new { BrojStudenata = 100 }));
        Assert.Equal(100, inserted.RowCount);
        Assert.Equal(first, inserted.Rows[0].Mb);
        Assert.Equal(Studenti + 100, await CountAsync("studenti"));
        AssertMetrics(inserted.Metrics);

        var updated = await ReadAsync(await Client.PutAsJsonAsync(
            "slucaj1/test5-izmena?prikazi=1000",
            new { PocetniMb = first, KrajnjiMb = last, NoviPttBroj = "GEN0000007" }));
        Assert.Equal(100, updated.RowCount);
        Assert.Equal(100, updated.Rows.Count);
        Assert.All(updated.Rows, s => Assert.Equal("GEN0000007", s.PttBrojPrebivaliste));
        AssertMetrics(updated.Metrics);

        var deleted = await ReadAsync(
            await Client.DeleteAsync($"slucaj1/test6-brisanje?pocetniMb={first}&krajnjiMb={last}"));
        Assert.Equal(100, deleted.RowCount);
        AssertMetrics(deleted.Metrics);

        // The original students are untouched.
        var all = await GetAsync<StudentSaMestima>("test3-sa-mestima?prikazi=0");
        Assert.Equal(Studenti, all.RowCount);
        Assert.Empty(all.Rows);
    }

    [Fact]
    public async Task Invalid_writes_are_rejected()
    {
        var withoutPlaces = await Client.PostAsJsonAsync("slucaj1/test4-unos", new { BrojStudenata = 1 });
        await GenerateAsync();
        var missingPlace = await Client.PutAsJsonAsync(
            "slucaj1/test5-izmena", new { PocetniMb = Mb(1), KrajnjiMb = Mb(10), NoviPttBroj = "99999" });

        Assert.Equal(HttpStatusCode.Conflict, withoutPlaces.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, missingPlace.StatusCode);
        Assert.Equal(Generated[0], Assert.Single((await GetAsync<Student>($"test1-po-mb?mb={Mb(1)}")).Rows));
    }

    protected async Task<PodaciResponse> GenerateAsync()
    {
        var response = await Client.PostAsJsonAsync(
            "slucaj1/podaci", new { BrojStudenata = Studenti, BrojMesta = Mesta });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PodaciResponse>())!;
    }

    protected async Task<TestResult<TRow>> GetAsync<TRow>(string url) =>
        (await Client.GetFromJsonAsync<TestResult<TRow>>($"slucaj1/{url}"))!;

    private static async Task<TestResult<Student>> ReadAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TestResult<Student>>())!;
    }

    private void AssertMetrics(QueryMetrics metrics)
    {
        Assert.True(metrics.ExecutionTimeMs > 0);
        Assert.True(metrics.ServerTimeMs >= 0);
        Assert.True(metrics.LogicalReads > 0);
        Assert.Equal(LogicalReadsUnit, metrics.LogicalReadsUnit);
        Assert.NotNull(metrics.CpuTimeMs);
        Assert.True(metrics.PhysicalReadsKb >= 0);
        Assert.True(metrics.StorageSizeKb > 0);
        Assert.NotEmpty(metrics.Details);
    }

    private async Task<int> CountAsync(string collection) =>
        (await Client.GetFromJsonAsync<List<object>>(collection))!.Count;

    private static object OwnStudent(string pttBroj) => new
    {
        Mb = "0101002710001", BrojIndeksa = "2025/0001", Ime = "Ana", Prezime = "Ilić", Adresa = "Ulica 1",
        PttBrojPrebivaliste = pttBroj
    };
}
