using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;

namespace MasterRad.Api.Repositories;

public interface IMestoRepository
{
    Task<IReadOnlyList<Mesto>> GetAllAsync(CancellationToken cancellationToken);

    Task<Mesto?> GetByIdAsync(string pttBroj, CancellationToken cancellationToken);

    /// <exception cref="ConflictException">The key is already used.</exception>
    Task InsertAsync(Mesto mesto, CancellationToken cancellationToken);

    /// <returns>False if the place does not exist.</returns>
    Task<bool> UpdateAsync(Mesto mesto, CancellationToken cancellationToken);

    /// <returns>False if the place does not exist.</returns>
    /// <exception cref="ConflictException">Another record still refers to the place.</exception>
    Task<bool> DeleteAsync(string pttBroj, CancellationToken cancellationToken);
}
