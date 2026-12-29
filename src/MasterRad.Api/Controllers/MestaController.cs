using System.ComponentModel.DataAnnotations;
using MasterRad.Api.Dtos;
using MasterRad.Api.Models;
using MasterRad.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasterRad.Api.Controllers;

public class MestaController(MestoService service) : DatabaseControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<Mesto>> GetAll(CancellationToken cancellationToken) =>
        service.GetAllAsync(cancellationToken);

    [HttpGet("{pttBroj}")]
    [ProducesResponseType<Mesto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<Mesto> GetById(string pttBroj, CancellationToken cancellationToken) =>
        service.GetByIdAsync(pttBroj, cancellationToken);

    [HttpPost]
    [ProducesResponseType<Mesto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Mesto>> Create(
        string database, CreateMestoRequest request, CancellationToken cancellationToken)
    {
        var mesto = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { database, pttBroj = mesto.PttBroj }, mesto);
    }

    [HttpPut("{pttBroj}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        string pttBroj, UpdateMestoRequest request, CancellationToken cancellationToken)
    {
        await service.UpdateAsync(pttBroj, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{pttBroj}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(string pttBroj, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(pttBroj, cancellationToken);
        return NoContent();
    }

    [HttpDelete]
    [EndpointSummary("Delete places in a range of PTT numbers, both ends included; none if any is still in use")]
    [ProducesResponseType<BrisanjeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<BrisanjeResponse> DeleteRange(
        [Required] string pocetniPttBroj, [Required] string krajnjiPttBroj, CancellationToken cancellationToken) =>
        service.DeleteRangeAsync(pocetniPttBroj, krajnjiPttBroj, cancellationToken);
}
