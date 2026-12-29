using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;

namespace MasterRad.Api.Repositories;

public interface IDobavljacRepository
{
    Task<IReadOnlyList<Dobavljac>> GetAllAsync(CancellationToken cancellationToken);

    Task<Dobavljac?> GetByIdAsync(int sifra, CancellationToken cancellationToken);

    /// <exception cref="ConflictException">The key is already used.</exception>
    Task InsertAsync(Dobavljac dobavljac, CancellationToken cancellationToken);

    /// <returns>False if the supplier does not exist.</returns>
    Task<bool> UpdateAsync(Dobavljac dobavljac, CancellationToken cancellationToken);

    /// <returns>False if the supplier does not exist.</returns>
    Task<bool> DeleteAsync(int sifra, CancellationToken cancellationToken);
}
