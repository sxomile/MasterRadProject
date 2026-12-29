using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Testing;

namespace MasterRad.Api.Repositories;

/// <summary>
/// The measured test queries for Case 1. They are separate from the CRUD repositories, so that each
/// one runs exactly the query being compared and nothing else.
/// </summary>
public interface ISlucaj1TestRepository
{
    Task InsertGeneratedAsync(
        IEnumerable<Mesto> mesta, IEnumerable<Student> studenti, CancellationToken cancellationToken);

    /// <summary>Deletes generated records only and gives the freed space back.</summary>
    /// <exception cref="ConflictException">A record that was not generated refers to a generated place.</exception>
    Task<(long Studenti, long Mesta)> DeleteGeneratedAsync(CancellationToken cancellationToken);

    Task<int> CountGeneratedMestaAsync(CancellationToken cancellationToken);

    /// <returns>Null if there are no generated students.</returns>
    Task<string?> GetLastGeneratedMbAsync(CancellationToken cancellationToken);

    /// <summary>Test 1.</summary>
    Task<TestResult<Student>> FindByMbAsync(string mb, int maxRows, CancellationToken cancellationToken);

    /// <summary>Test 2.</summary>
    Task<TestResult<Student>> FindByPrebivalisteAsync(
        string pttBroj, int maxRows, CancellationToken cancellationToken);

    /// <summary>Test 3.</summary>
    Task<TestResult<StudentSaMestima>> GetWithPlacesAsync(int maxRows, CancellationToken cancellationToken);

    /// <summary>Test 4. The students are first put in a staging table or collection, which is not measured.</summary>
    Task<TestResult<Student>> InsertBatchAsync(
        IReadOnlyList<Student> studenti, int maxRows, CancellationToken cancellationToken);

    /// <summary>Test 5.</summary>
    Task<TestResult<Student>> UpdateBatchAsync(
        string pocetniMb, string krajnjiMb, string noviPttBroj, int maxRows, CancellationToken cancellationToken);

    /// <summary>Test 6.</summary>
    Task<TestResult<Student>> DeleteBatchAsync(
        string pocetniMb, string krajnjiMb, CancellationToken cancellationToken);
}
