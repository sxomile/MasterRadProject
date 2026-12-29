using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;

namespace MasterRad.Api.Repositories;

public interface IProizvodRepository
{
    Task<IReadOnlyList<ProizvodDetails>> GetAllAsync(CancellationToken cancellationToken);

    Task<ProizvodDetails?> GetByIdAsync(int sifra, CancellationToken cancellationToken);

    /// <exception cref="ConflictException">The key is already used.</exception>
    Task InsertAsync(Proizvod proizvod, CancellationToken cancellationToken);

    /// <returns>False if the product does not exist.</returns>
    /// <exception cref="ConflictException">The product is of the other type.</exception>
    Task<bool> UpdateAsync(Proizvod proizvod, CancellationToken cancellationToken);

    /// <returns>False if the product does not exist.</returns>
    /// <exception cref="ConflictException">The product is a component, or an assembly that has components.</exception>
    Task<bool> DeleteAsync(int sifra, CancellationToken cancellationToken);

    /// <returns>False if the assembly does not exist.</returns>
    /// <exception cref="ConflictException">
    /// The product is not an assembly, the component does not exist, or it is already in the assembly.
    /// </exception>
    Task<bool> AddStavkaAsync(Stavka stavka, CancellationToken cancellationToken);

    /// <returns>False if the assembly has no such component.</returns>
    Task<bool> UpdateStavkaAsync(Stavka stavka, CancellationToken cancellationToken);

    /// <returns>False if the assembly has no such component.</returns>
    Task<bool> DeleteStavkaAsync(int sklopSifra, int proizvodSifra, CancellationToken cancellationToken);
}
