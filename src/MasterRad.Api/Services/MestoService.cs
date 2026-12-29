using MasterRad.Api.Dtos;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories;

namespace MasterRad.Api.Services;

// Keys are trimmed because SQL Server ignores trailing spaces when comparing them and MongoDB does not.
public class MestoService(IMestoRepository repository)
{
    public Task<IReadOnlyList<Mesto>> GetAllAsync(CancellationToken cancellationToken) =>
        repository.GetAllAsync(cancellationToken);

    public async Task<Mesto> GetByIdAsync(string pttBroj, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(pttBroj.Trim(), cancellationToken) ?? throw NotFound(pttBroj);

    public async Task<Mesto> CreateAsync(CreateMestoRequest request, CancellationToken cancellationToken)
    {
        var mesto = new Mesto(request.PttBroj.Trim(), request.Naziv, request.Skracenica);
        await repository.InsertAsync(mesto, cancellationToken);
        return mesto;
    }

    public async Task UpdateAsync(string pttBroj, UpdateMestoRequest request, CancellationToken cancellationToken)
    {
        var mesto = new Mesto(pttBroj.Trim(), request.Naziv, request.Skracenica);
        if (!await repository.UpdateAsync(mesto, cancellationToken))
        {
            throw NotFound(pttBroj);
        }
    }

    public async Task DeleteAsync(string pttBroj, CancellationToken cancellationToken)
    {
        if (!await repository.DeleteAsync(pttBroj.Trim(), cancellationToken))
        {
            throw NotFound(pttBroj);
        }
    }

    public async Task<BrisanjeResponse> DeleteRangeAsync(
        string pocetniPttBroj, string krajnjiPttBroj, CancellationToken cancellationToken) =>
        new(await repository.DeleteRangeAsync(pocetniPttBroj.Trim(), krajnjiPttBroj.Trim(), cancellationToken));

    private static NotFoundException NotFound(string pttBroj) => new($"Mesto '{pttBroj}' does not exist.");
}
