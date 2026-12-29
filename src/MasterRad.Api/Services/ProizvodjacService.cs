using MasterRad.Api.Dtos;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories;

namespace MasterRad.Api.Services;

public class ProizvodjacService(IProizvodjacRepository repository)
{
    public Task<IReadOnlyList<ProizvodjacDetails>> GetAllAsync(CancellationToken cancellationToken) =>
        repository.GetAllAsync(cancellationToken);

    public async Task<ProizvodjacDetails> GetByIdAsync(int proizvodjacId, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(proizvodjacId, cancellationToken) ?? throw NotFound(proizvodjacId);

    public async Task<Proizvodjac> CreateAsync(CreateProizvodjacRequest request, CancellationToken cancellationToken)
    {
        var proizvodjac = ToModel(0, request, request.StatusAktivan);
        var proizvodjacId = await repository.InsertAsync(proizvodjac, cancellationToken);
        return proizvodjac with { ProizvodjacId = proizvodjacId };
    }

    public async Task UpdateAsync(
        int proizvodjacId, UpdateProizvodjacRequest request, CancellationToken cancellationToken)
    {
        var proizvodjac = ToModel(proizvodjacId, request, request.StatusAktivan);
        if (!await repository.UpdateAsync(proizvodjac, cancellationToken))
        {
            throw NotFound(proizvodjacId);
        }
    }

    public async Task DeleteAsync(int proizvodjacId, CancellationToken cancellationToken)
    {
        if (!await repository.DeleteAsync(proizvodjacId, cancellationToken))
        {
            throw NotFound(proizvodjacId);
        }
    }

    public async Task<Sediste> AddSedisteAsync(
        int proizvodjacId, CreateSedisteRequest request, CancellationToken cancellationToken)
    {
        var sediste = new Sediste(proizvodjacId, request.PttBroj.Trim(), request.Od!.Value);
        if (!await repository.AddSedisteAsync(sediste, cancellationToken))
        {
            throw NotFound(proizvodjacId);
        }

        return sediste;
    }

    public async Task DeleteSedisteAsync(
        int proizvodjacId, string pttBroj, DateOnly od, CancellationToken cancellationToken)
    {
        if (!await repository.DeleteSedisteAsync(new Sediste(proizvodjacId, pttBroj.Trim(), od), cancellationToken))
        {
            throw new NotFoundException(
                $"Proizvodjac '{proizvodjacId}' has no seat at '{pttBroj}' from {od:yyyy-MM-dd}.");
        }
    }

    private static Proizvodjac ToModel(int proizvodjacId, ProizvodjacRequest request, bool? statusAktivan) => new(
        proizvodjacId,
        request.Naziv,
        request.SkraceniNaziv,
        request.Telefon,
        request.Email,
        request.WebSajt,
        request.GodinaOsnivanja,
        request.Delatnost,
        statusAktivan);

    private static NotFoundException NotFound(int proizvodjacId) =>
        new($"Proizvodjac '{proizvodjacId}' does not exist.");
}
