using System.Diagnostics;
using MasterRad.Api.Dtos;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories;
using MasterRad.Api.Testing;

namespace MasterRad.Api.Services;

public class Slucaj1TestService(
    ISlucaj1TestRepository repository, IMestoRepository mestoRepository, MeasurementLock measurementLock)
{
    public Task<PodaciResponse> GenerateAsync(
        GenerisanjePodatakaRequest request, CancellationToken cancellationToken) =>
        measurementLock.RunAsync(async () =>
        {
            if (await repository.CountGeneratedMestaAsync(cancellationToken) > 0)
            {
                throw new ConflictException("Generated data already exists. Delete it first.");
            }

            var start = Stopwatch.GetTimestamp();
            await repository.InsertGeneratedAsync(
                Slucaj1Generator.GenerateMesta(request.BrojMesta),
                Slucaj1Generator.GenerateStudenti(1, request.BrojStudenata, request.BrojMesta),
                cancellationToken);

            return new PodaciResponse(request.BrojStudenata, request.BrojMesta, ElapsedMs(start));
        }, cancellationToken);

    public Task<PodaciResponse> DeleteGeneratedAsync(CancellationToken cancellationToken) =>
        measurementLock.RunAsync(async () =>
        {
            var start = Stopwatch.GetTimestamp();
            var (studenti, mesta) = await repository.DeleteGeneratedAsync(cancellationToken);

            return new PodaciResponse(studenti, mesta, ElapsedMs(start));
        }, cancellationToken);

    public Task<TestResult<Student>> FindByMbAsync(string mb, int maxRows, CancellationToken cancellationToken) =>
        measurementLock.RunAsync(
            () => repository.FindByMbAsync(mb.Trim(), maxRows, cancellationToken), cancellationToken);

    public Task<TestResult<Student>> FindByPrebivalisteAsync(
        string pttBroj, int maxRows, CancellationToken cancellationToken) =>
        measurementLock.RunAsync(
            () => repository.FindByPrebivalisteAsync(pttBroj.Trim(), maxRows, cancellationToken), cancellationToken);

    public Task<TestResult<StudentSaMestima>> GetWithPlacesAsync(int maxRows, CancellationToken cancellationToken) =>
        measurementLock.RunAsync(() => repository.GetWithPlacesAsync(maxRows, cancellationToken), cancellationToken);

    /// <summary>Inserts new generated students, numbered after the last existing one.</summary>
    public Task<TestResult<Student>> InsertBatchAsync(
        UnosStudenataRequest request, int maxRows, CancellationToken cancellationToken) =>
        measurementLock.RunAsync(async () =>
        {
            var brojMesta = await repository.CountGeneratedMestaAsync(cancellationToken);
            if (brojMesta == 0)
            {
                throw new ConflictException("There are no generated places for the new students. Generate data first.");
            }

            var lastMb = await repository.GetLastGeneratedMbAsync(cancellationToken);
            var first = lastMb is null ? 1 : Slucaj1Generator.Number(lastMb) + 1;
            var studenti = Slucaj1Generator.GenerateStudenti(first, request.BrojStudenata, brojMesta).ToList();

            return await repository.InsertBatchAsync(studenti, maxRows, cancellationToken);
        }, cancellationToken);

    public Task<TestResult<Student>> UpdateBatchAsync(
        IzmenaPrebivalistaRequest request, int maxRows, CancellationToken cancellationToken) =>
        measurementLock.RunAsync(async () =>
        {
            // Checked for both databases and not measured: MongoDB would accept a place that does not exist.
            var noviPttBroj = request.NoviPttBroj.Trim();
            if (await mestoRepository.GetByIdAsync(noviPttBroj, cancellationToken) is null)
            {
                throw new ConflictException($"Mesto '{noviPttBroj}' does not exist.");
            }

            return await repository.UpdateBatchAsync(
                request.PocetniMb.Trim(), request.KrajnjiMb.Trim(), noviPttBroj, maxRows, cancellationToken);
        }, cancellationToken);

    public Task<TestResult<Student>> DeleteBatchAsync(
        string pocetniMb, string krajnjiMb, CancellationToken cancellationToken) =>
        measurementLock.RunAsync(
            () => repository.DeleteBatchAsync(pocetniMb.Trim(), krajnjiMb.Trim(), cancellationToken),
            cancellationToken);

    private static double ElapsedMs(long start) =>
        Math.Round(Stopwatch.GetElapsedTime(start).TotalMilliseconds, 1);
}
