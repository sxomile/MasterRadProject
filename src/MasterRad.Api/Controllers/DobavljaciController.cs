using MasterRad.Api.Dtos;
using MasterRad.Api.Models;
using MasterRad.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasterRad.Api.Controllers;

public class DobavljaciController(DobavljacService service) : DatabaseControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<Dobavljac>> GetAll(CancellationToken cancellationToken) =>
        service.GetAllAsync(cancellationToken);

    [HttpGet("{sifra:int}")]
    [ProducesResponseType<Dobavljac>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<Dobavljac> GetById(int sifra, CancellationToken cancellationToken) =>
        service.GetByIdAsync(sifra, cancellationToken);

    [HttpPost]
    [ProducesResponseType<Dobavljac>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Dobavljac>> Create(
        string database, CreateDobavljacRequest request, CancellationToken cancellationToken)
    {
        var dobavljac = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { database, dobavljac.Sifra }, dobavljac);
    }

    [HttpPut("{sifra:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        int sifra, UpdateDobavljacRequest request, CancellationToken cancellationToken)
    {
        await service.UpdateAsync(sifra, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{sifra:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int sifra, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(sifra, cancellationToken);
        return NoContent();
    }
}
