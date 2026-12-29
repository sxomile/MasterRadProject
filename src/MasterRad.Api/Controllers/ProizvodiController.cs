using MasterRad.Api.Dtos;
using MasterRad.Api.Models;
using MasterRad.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasterRad.Api.Controllers;

public class ProizvodiController(ProizvodService service) : DatabaseControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ProizvodDetails>> GetAll(CancellationToken cancellationToken) =>
        service.GetAllAsync(cancellationToken);

    [HttpGet("{sifra:int}")]
    [ProducesResponseType<ProizvodDetails>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ProizvodDetails> GetById(int sifra, CancellationToken cancellationToken) =>
        service.GetByIdAsync(sifra, cancellationToken);

    [HttpPost]
    [ProducesResponseType<Proizvod>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Proizvod>> Create(
        string database, CreateProizvodRequest request, CancellationToken cancellationToken)
    {
        var proizvod = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { database, proizvod.Sifra }, proizvod);
    }

    /// <summary>Vrsta must match the stored type, because a product cannot change it.</summary>
    [HttpPut("{sifra:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        int sifra, UpdateProizvodRequest request, CancellationToken cancellationToken)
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

    /// <summary>Adds a component to an assembly.</summary>
    [HttpPost("{sifra:int}/stavke")]
    [ProducesResponseType<Stavka>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Stavka>> AddStavka(
        string database, int sifra, CreateStavkaRequest request, CancellationToken cancellationToken)
    {
        var stavka = await service.AddStavkaAsync(sifra, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { database, sifra }, stavka);
    }

    /// <summary>Changes the quantity of a component.</summary>
    [HttpPut("{sifra:int}/stavke/{proizvodSifra:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStavka(
        int sifra, int proizvodSifra, UpdateStavkaRequest request, CancellationToken cancellationToken)
    {
        await service.UpdateStavkaAsync(sifra, proizvodSifra, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{sifra:int}/stavke/{proizvodSifra:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteStavka(
        int sifra, int proizvodSifra, CancellationToken cancellationToken)
    {
        await service.DeleteStavkaAsync(sifra, proizvodSifra, cancellationToken);
        return NoContent();
    }
}
