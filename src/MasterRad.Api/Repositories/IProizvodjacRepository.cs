using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;

namespace MasterRad.Api.Repositories;

public interface IProizvodjacRepository
{
    Task<IReadOnlyList<ProizvodjacDetails>> GetAllAsync(CancellationToken cancellationToken);

    Task<ProizvodjacDetails?> GetByIdAsync(int proizvodjacId, CancellationToken cancellationToken);

    /// <returns>The id assigned by the database.</returns>
    Task<int> InsertAsync(Proizvodjac proizvodjac, CancellationToken cancellationToken);

    /// <returns>False if the manufacturer does not exist.</returns>
    Task<bool> UpdateAsync(Proizvodjac proizvodjac, CancellationToken cancellationToken);

    /// <returns>False if the manufacturer does not exist.</returns>
    /// <exception cref="ConflictException">The manufacturer still has seats.</exception>
    Task<bool> DeleteAsync(int proizvodjacId, CancellationToken cancellationToken);

    /// <returns>False if the manufacturer does not exist.</returns>
    /// <exception cref="ConflictException">The place does not exist, or the same seat is already recorded.</exception>
    Task<bool> AddSedisteAsync(Sediste sediste, CancellationToken cancellationToken);

    /// <returns>False if the manufacturer has no such seat.</returns>
    Task<bool> DeleteSedisteAsync(Sediste sediste, CancellationToken cancellationToken);
}
