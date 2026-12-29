using MasterRad.Api.Dtos;
using MasterRad.Api.Models;
using MasterRad.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasterRad.Api.Controllers;

public class ZaposleniController(ZaposleniService service) : DatabaseControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ZaposleniDetails>> GetAll(CancellationToken cancellationToken) =>
        service.GetAllAsync(cancellationToken);

    [HttpGet("{sifra:int}")]
    [ProducesResponseType<ZaposleniDetails>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ZaposleniDetails> GetById(int sifra, CancellationToken cancellationToken) =>
        service.GetByIdAsync(sifra, cancellationToken);

    [HttpPost]
    [ProducesResponseType<Zaposleni>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Zaposleni>> Create(
        string database, CreateZaposleniRequest request, CancellationToken cancellationToken)
    {
        var zaposleni = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { database, zaposleni.Sifra }, zaposleni);
    }

    [HttpPut("{sifra:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        int sifra, UpdateZaposleniRequest request, CancellationToken cancellationToken)
    {
        await service.UpdateAsync(sifra, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{sifra:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int sifra, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(sifra, cancellationToken);
        return NoContent();
    }
}
