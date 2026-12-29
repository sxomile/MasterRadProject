using System.ComponentModel.DataAnnotations;
using MasterRad.Api.Dtos;
using MasterRad.Api.Models;
using MasterRad.Api.Services;
using MasterRad.Api.Testing;
using Microsoft.AspNetCore.Mvc;

namespace MasterRad.Api.Controllers;

/// <summary>Test data and measured queries for Case 1. "prikazi" limits only the rows shown, not the query.</summary>
public class Slucaj1Controller(Slucaj1TestService service) : DatabaseControllerBase
{
    private const int DefaultRows = 20;
    private const int MaxRows = 1000;

    [HttpPost("podaci")]
    [EndpointSummary("Generate test students and places")]
    [ProducesResponseType<PodaciResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PodaciResponse> Generate(
        GenerisanjePodatakaRequest request, CancellationToken cancellationToken) =>
        service.GenerateAsync(request, cancellationToken);

    [HttpDelete("podaci")]
    [EndpointSummary("Delete all generated students and places; other records stay")]
    [ProducesResponseType<PodaciResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PodaciResponse> DeleteGenerated(CancellationToken cancellationToken) =>
        service.DeleteGeneratedAsync(cancellationToken);

    [HttpGet("test1-po-mb")]
    [EndpointSummary("Test 1: find a student by MB")]
    public Task<TestResult<Student>> FindByMb(
        [Required] string mb, [Range(0, MaxRows)] int prikazi = DefaultRows,
        CancellationToken cancellationToken = default) =>
        service.FindByMbAsync(mb, prikazi, cancellationToken);

    [HttpGet("test2-po-prebivalistu")]
    [EndpointSummary("Test 2: find students by place of residence")]
    public Task<TestResult<Student>> FindByPrebivaliste(
        [Required] string pttBroj, [Range(0, MaxRows)] int prikazi = DefaultRows,
        CancellationToken cancellationToken = default) =>
        service.FindByPrebivalisteAsync(pttBroj, prikazi, cancellationToken);

    [HttpGet("test3-sa-mestima")]
    [EndpointSummary("Test 3: list students with residence and birthplace")]
    public Task<TestResult<StudentSaMestima>> GetWithPlaces(
        [Range(0, MaxRows)] int prikazi = DefaultRows, CancellationToken cancellationToken = default) =>
        service.GetWithPlacesAsync(prikazi, cancellationToken);

    [HttpPost("test4-unos")]
    [EndpointSummary("Test 4: insert a batch of new students")]
    [ProducesResponseType<TestResult<Student>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<TestResult<Student>> InsertBatch(
        UnosStudenataRequest request, [Range(0, MaxRows)] int prikazi = DefaultRows,
        CancellationToken cancellationToken = default) =>
        service.InsertBatchAsync(request, prikazi, cancellationToken);

    [HttpPut("test5-izmena")]
    [EndpointSummary("Test 5: change the residence of students in a range of MB")]
    [ProducesResponseType<TestResult<Student>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<TestResult<Student>> UpdateBatch(
        IzmenaPrebivalistaRequest request, [Range(0, MaxRows)] int prikazi = DefaultRows,
        CancellationToken cancellationToken = default) =>
        service.UpdateBatchAsync(request, prikazi, cancellationToken);

    [HttpDelete("test6-brisanje")]
    [EndpointSummary("Test 6: delete students in a range of MB")]
    public Task<TestResult<Student>> DeleteBatch(
        [Required] string pocetniMb, [Required] string krajnjiMb, CancellationToken cancellationToken) =>
        service.DeleteBatchAsync(pocetniMb, krajnjiMb, cancellationToken);
}
