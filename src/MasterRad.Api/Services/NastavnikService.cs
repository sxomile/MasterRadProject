using MasterRad.Api.Dtos;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories;

namespace MasterRad.Api.Services;

// Keys are trimmed because SQL Server ignores trailing spaces when comparing them and MongoDB does not.
public class NastavnikService(INastavnikRepository repository)
{
    public Task<IReadOnlyList<NastavnikDetails>> GetAllAsync(CancellationToken cancellationToken) =>
        repository.GetAllAsync(cancellationToken);

    public async Task<NastavnikDetails> GetByIdAsync(string maticniBroj, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(maticniBroj.Trim(), cancellationToken) ?? throw NotFound(maticniBroj);

    public async Task<Nastavnik> CreateAsync(CreateNastavnikRequest request, CancellationToken cancellationToken)
    {
        var nastavnik = new Nastavnik(request.MaticniBroj.Trim(), request.Ime, request.Prezime);
        await repository.InsertAsync(nastavnik, cancellationToken);
        return nastavnik;
    }

    public async Task UpdateAsync(
        string maticniBroj, UpdateNastavnikRequest request, CancellationToken cancellationToken)
    {
        var nastavnik = new Nastavnik(maticniBroj.Trim(), request.Ime, request.Prezime);
        if (!await repository.UpdateAsync(nastavnik, cancellationToken))
        {
            throw NotFound(maticniBroj);
        }
    }

    public async Task DeleteAsync(string maticniBroj, CancellationToken cancellationToken)
    {
        if (!await repository.DeleteAsync(maticniBroj.Trim(), cancellationToken))
        {
            throw NotFound(maticniBroj);
        }
    }

    public async Task<Plata> AddPlataAsync(
        string maticniBroj, CreatePlataRequest request, CancellationToken cancellationToken)
    {
        var plata = ToModel(maticniBroj, request.RedniBroj!.Value, request);
        if (!await repository.AddPlataAsync(plata, cancellationToken))
        {
            throw NotFound(maticniBroj);
        }

        return plata;
    }

    public async Task UpdatePlataAsync(
        string maticniBroj, int redniBroj, UpdatePlataRequest request, CancellationToken cancellationToken)
    {
        if (!await repository.UpdatePlataAsync(ToModel(maticniBroj, redniBroj, request), cancellationToken))
        {
            throw PlataNotFound(maticniBroj, redniBroj);
        }
    }

    public async Task DeletePlataAsync(string maticniBroj, int redniBroj, CancellationToken cancellationToken)
    {
        if (!await repository.DeletePlataAsync(maticniBroj.Trim(), redniBroj, cancellationToken))
        {
            throw PlataNotFound(maticniBroj, redniBroj);
        }
    }

    private static Plata ToModel(string maticniBroj, int redniBroj, UpdatePlataRequest request) => new(
        maticniBroj.Trim(),
        redniBroj,
        ColumnPrecision.ToDateTimeColumn(request.DatumIsplate),
        ColumnPrecision.ToMoneyColumn(request.Iznos));

    private static NotFoundException NotFound(string maticniBroj) =>
        new($"Nastavnik '{maticniBroj}' does not exist.");

    private static NotFoundException PlataNotFound(string maticniBroj, int redniBroj) =>
        new($"Nastavnik '{maticniBroj}' has no salary number {redniBroj}.");
}
