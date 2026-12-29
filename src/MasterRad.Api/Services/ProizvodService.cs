using MasterRad.Api.Dtos;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories;

namespace MasterRad.Api.Services;

public class ProizvodService(IProizvodRepository repository)
{
    public Task<IReadOnlyList<ProizvodDetails>> GetAllAsync(CancellationToken cancellationToken) =>
        repository.GetAllAsync(cancellationToken);

    public async Task<ProizvodDetails> GetByIdAsync(int sifra, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(sifra, cancellationToken) ?? throw NotFound(sifra);

    public async Task<Proizvod> CreateAsync(CreateProizvodRequest request, CancellationToken cancellationToken)
    {
        var proizvod = ToModel(request.Sifra!.Value, request);
        await repository.InsertAsync(proizvod, cancellationToken);
        return proizvod;
    }

    public async Task UpdateAsync(int sifra, UpdateProizvodRequest request, CancellationToken cancellationToken)
    {
        if (!await repository.UpdateAsync(ToModel(sifra, request), cancellationToken))
        {
            throw NotFound(sifra);
        }
    }

    public async Task DeleteAsync(int sifra, CancellationToken cancellationToken)
    {
        if (!await repository.DeleteAsync(sifra, cancellationToken))
        {
            throw NotFound(sifra);
        }
    }

    public async Task<Stavka> AddStavkaAsync(
        int sklopSifra, CreateStavkaRequest request, CancellationToken cancellationToken)
    {
        var stavka = new Stavka(sklopSifra, request.ProizvodSifra!.Value, request.Kolicina!.Value);

        // The DDL would allow this; longer cycles (A contains B, B contains A) are not checked.
        if (stavka.SklopSifra == stavka.ProizvodSifra)
        {
            throw new ConflictException("An assembly cannot contain itself.");
        }

        if (!await repository.AddStavkaAsync(stavka, cancellationToken))
        {
            throw NotFound(sklopSifra);
        }

        return stavka;
    }

    public async Task UpdateStavkaAsync(
        int sklopSifra, int proizvodSifra, UpdateStavkaRequest request, CancellationToken cancellationToken)
    {
        var stavka = new Stavka(sklopSifra, proizvodSifra, request.Kolicina!.Value);
        if (!await repository.UpdateStavkaAsync(stavka, cancellationToken))
        {
            throw StavkaNotFound(sklopSifra, proizvodSifra);
        }
    }

    public async Task DeleteStavkaAsync(int sklopSifra, int proizvodSifra, CancellationToken cancellationToken)
    {
        if (!await repository.DeleteStavkaAsync(sklopSifra, proizvodSifra, cancellationToken))
        {
            throw StavkaNotFound(sklopSifra, proizvodSifra);
        }
    }

    private static Proizvod ToModel(int sifra, UpdateProizvodRequest request) => new(
        sifra,
        request.Naziv,
        request.Vrsta,
        ColumnPrecision.ToDecimalColumn(request.Tezina),
        ColumnPrecision.ToDecimalColumn(request.Cena));

    private static NotFoundException NotFound(int sifra) => new($"Proizvod '{sifra}' does not exist.");

    private static NotFoundException StavkaNotFound(int sklopSifra, int proizvodSifra) =>
        new($"Assembly '{sklopSifra}' has no component '{proizvodSifra}'.");
}
