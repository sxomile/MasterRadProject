using MasterRad.Api.Dtos;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories;

namespace MasterRad.Api.Services;

public class DobavljacService(IDobavljacRepository repository)
{
    public Task<IReadOnlyList<Dobavljac>> GetAllAsync(CancellationToken cancellationToken) =>
        repository.GetAllAsync(cancellationToken);

    public async Task<Dobavljac> GetByIdAsync(int sifra, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(sifra, cancellationToken) ?? throw NotFound(sifra);

    public async Task<Dobavljac> CreateAsync(CreateDobavljacRequest request, CancellationToken cancellationToken)
    {
        var dobavljac = ToModel(request.Sifra!.Value, request);
        await repository.InsertAsync(dobavljac, cancellationToken);
        return dobavljac;
    }

    public async Task UpdateAsync(int sifra, UpdateDobavljacRequest request, CancellationToken cancellationToken)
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

    private static Dobavljac ToModel(int sifra, UpdateDobavljacRequest request) => new(
        sifra,
        request.Naziv,
        request.Adresa,
        request.Vrsta,
        request.Mesto,
        request.Tip,
        string.IsNullOrWhiteSpace(request.Drzava) ? null : request.Drzava);

    private static NotFoundException NotFound(int sifra) => new($"Dobavljac '{sifra}' does not exist.");
}
