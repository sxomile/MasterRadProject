using MasterRad.Api.Dtos;
using MasterRad.Api.Models;
using MasterRad.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasterRad.Api.Controllers;

public class StudentiController(StudentService service) : DatabaseControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<StudentDetails>> GetAll(CancellationToken cancellationToken) =>
        service.GetAllAsync(cancellationToken);

    [HttpGet("{mb}")]
    [ProducesResponseType<StudentDetails>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<StudentDetails> GetById(string mb, CancellationToken cancellationToken) =>
        service.GetByIdAsync(mb, cancellationToken);

    [HttpPost]
    [ProducesResponseType<Student>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Student>> Create(
        string database, CreateStudentRequest request, CancellationToken cancellationToken)
    {
        var student = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { database, mb = student.Mb }, student);
    }

    [HttpPut("{mb}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        string mb, UpdateStudentRequest request, CancellationToken cancellationToken)
    {
        await service.UpdateAsync(mb, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{mb}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string mb, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(mb, cancellationToken);
        return NoContent();
    }
}
