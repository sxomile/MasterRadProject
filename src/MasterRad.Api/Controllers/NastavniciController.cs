using MasterRad.Api.Dtos;
using MasterRad.Api.Models;
using MasterRad.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasterRad.Api.Controllers;

public class NastavniciController(NastavnikService service) : DatabaseControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<NastavnikDetails>> GetAll(CancellationToken cancellationToken) =>
        service.GetAllAsync(cancellationToken);

    [HttpGet("{maticniBroj}")]
    [ProducesResponseType<NastavnikDetails>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<NastavnikDetails> GetById(string maticniBroj, CancellationToken cancellationToken) =>
        service.GetByIdAsync(maticniBroj, cancellationToken);

    [HttpPost]
    [ProducesResponseType<Nastavnik>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Nastavnik>> Create(
        string database, CreateNastavnikRequest request, CancellationToken cancellationToken)
    {
        var nastavnik = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { database, nastavnik.MaticniBroj }, nastavnik);
    }

    [HttpPut("{maticniBroj}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        string maticniBroj, UpdateNastavnikRequest request, CancellationToken cancellationToken)
    {
        await service.UpdateAsync(maticniBroj, request, cancellationToken);
        return NoContent();
    }

    /// <summary>Deletes the teacher together with all salaries.</summary>
    [HttpDelete("{maticniBroj}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string maticniBroj, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(maticniBroj, cancellationToken);
        return NoContent();
    }

    [HttpPost("{maticniBroj}/plate")]
    [ProducesResponseType<Plata>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Plata>> AddPlata(
        string database, string maticniBroj, CreatePlataRequest request, CancellationToken cancellationToken)
    {
        var plata = await service.AddPlataAsync(maticniBroj, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { database, plata.MaticniBroj }, plata);
    }

    [HttpPut("{maticniBroj}/plate/{redniBroj:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdatePlata(
        string maticniBroj, int redniBroj, UpdatePlataRequest request, CancellationToken cancellationToken)
    {
        await service.UpdatePlataAsync(maticniBroj, redniBroj, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{maticniBroj}/plate/{redniBroj:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePlata(
        string maticniBroj, int redniBroj, CancellationToken cancellationToken)
    {
        await service.DeletePlataAsync(maticniBroj, redniBroj, cancellationToken);
        return NoContent();
    }
}
