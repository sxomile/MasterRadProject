using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;

namespace MasterRad.Api.Repositories;

public interface IZaposleniRepository
{
    Task<IReadOnlyList<ZaposleniDetails>> GetAllAsync(CancellationToken cancellationToken);

    Task<ZaposleniDetails?> GetByIdAsync(int sifra, CancellationToken cancellationToken);

    /// <exception cref="ConflictException">The key is already used, or the supervisor does not exist.</exception>
    Task InsertAsync(Zaposleni zaposleni, CancellationToken cancellationToken);

    /// <returns>False if the employee does not exist.</returns>
    /// <exception cref="ConflictException">The supervisor does not exist.</exception>
    Task<bool> UpdateAsync(Zaposleni zaposleni, CancellationToken cancellationToken);

    /// <returns>False if the employee does not exist.</returns>
    /// <exception cref="ConflictException">The employee still supervises someone else.</exception>
    Task<bool> DeleteAsync(int sifra, CancellationToken cancellationToken);
}
