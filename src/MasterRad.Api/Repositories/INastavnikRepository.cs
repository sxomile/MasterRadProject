using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;

namespace MasterRad.Api.Repositories;

public interface INastavnikRepository
{
    Task<IReadOnlyList<NastavnikDetails>> GetAllAsync(CancellationToken cancellationToken);

    Task<NastavnikDetails?> GetByIdAsync(string maticniBroj, CancellationToken cancellationToken);

    /// <exception cref="ConflictException">The key is already used.</exception>
    Task InsertAsync(Nastavnik nastavnik, CancellationToken cancellationToken);

    /// <returns>False if the teacher does not exist.</returns>
    Task<bool> UpdateAsync(Nastavnik nastavnik, CancellationToken cancellationToken);

    /// <summary>Deletes the teacher together with all salaries.</summary>
    /// <returns>False if the teacher does not exist.</returns>
    Task<bool> DeleteAsync(string maticniBroj, CancellationToken cancellationToken);

    /// <returns>False if the teacher does not exist.</returns>
    /// <exception cref="ConflictException">The teacher already has a salary with this number.</exception>
    Task<bool> AddPlataAsync(Plata plata, CancellationToken cancellationToken);

    /// <returns>False if the teacher has no such salary.</returns>
    Task<bool> UpdatePlataAsync(Plata plata, CancellationToken cancellationToken);

    /// <returns>False if the teacher has no such salary.</returns>
    Task<bool> DeletePlataAsync(string maticniBroj, int redniBroj, CancellationToken cancellationToken);
}
