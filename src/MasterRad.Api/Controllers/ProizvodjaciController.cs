using MasterRad.Api.Dtos;
using MasterRad.Api.Models;
using MasterRad.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasterRad.Api.Controllers;

public class ProizvodjaciController(ProizvodjacService service) : DatabaseControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ProizvodjacDetails>> GetAll(CancellationToken cancellationToken) =>
        service.GetAllAsync(cancellationToken);

    [HttpGet("{proizvodjacId:int}")]
    [ProducesResponseType<ProizvodjacDetails>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ProizvodjacDetails> GetById(int proizvodjacId, CancellationToken cancellationToken) =>
        service.GetByIdAsync(proizvodjacId, cancellationToken);

    [HttpPost]
    [ProducesResponseType<Proizvodjac>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Proizvodjac>> Create(
        string database, CreateProizvodjacRequest request, CancellationToken cancellationToken)
    {
        var proizvodjac = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { database, proizvodjac.ProizvodjacId }, proizvodjac);
    }

    [HttpPut("{proizvodjacId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        int proizvodjacId, UpdateProizvodjacRequest request, CancellationToken cancellationToken)
    {
        await service.UpdateAsync(proizvodjacId, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{proizvodjacId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int proizvodjacId, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(proizvodjacId, cancellationToken);
        return NoContent();
    }

    /// <summary>Adds a seat to the history. All its fields form the key, so a wrong one is deleted and added again.</summary>
    [HttpPost("{proizvodjacId:int}/sedista")]
    [ProducesResponseType<Sediste>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Sediste>> AddSediste(
        string database, int proizvodjacId, CreateSedisteRequest request, CancellationToken cancellationToken)
    {
        var sediste = await service.AddSedisteAsync(proizvodjacId, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { database, proizvodjacId }, sediste);
    }

    [HttpDelete("{proizvodjacId:int}/sedista/{pttBroj}/{od}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSediste(
        int proizvodjacId, string pttBroj, DateOnly od, CancellationToken cancellationToken)
    {
        await service.DeleteSedisteAsync(proizvodjacId, pttBroj, od, cancellationToken);
        return NoContent();
    }
}
