using MasterRad.Api.Dtos;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories;

namespace MasterRad.Api.Services;

public class ZaposleniService(IZaposleniRepository repository)
{
    public Task<IReadOnlyList<ZaposleniDetails>> GetAllAsync(CancellationToken cancellationToken) =>
        repository.GetAllAsync(cancellationToken);

    public async Task<ZaposleniDetails> GetByIdAsync(int sifra, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(sifra, cancellationToken) ?? throw NotFound(sifra);

    public async Task<Zaposleni> CreateAsync(CreateZaposleniRequest request, CancellationToken cancellationToken)
    {
        var zaposleni = ToModel(request.Sifra!.Value, request);
        await repository.InsertAsync(zaposleni, cancellationToken);
        return zaposleni;
    }

    public async Task UpdateAsync(int sifra, UpdateZaposleniRequest request, CancellationToken cancellationToken)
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

    private static Zaposleni ToModel(int sifra, UpdateZaposleniRequest request) =>
        new(sifra, request.Ime, request.Prezime, request.NadredjeniSifra!.Value);

    private static NotFoundException NotFound(int sifra) => new($"Zaposleni '{sifra}' does not exist.");
}
