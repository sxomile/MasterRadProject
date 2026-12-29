using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;

namespace MasterRad.Api.Repositories;

public interface IStudentRepository
{
    Task<IReadOnlyList<StudentDetails>> GetAllAsync(CancellationToken cancellationToken);

    Task<StudentDetails?> GetByIdAsync(string mb, CancellationToken cancellationToken);

    /// <exception cref="ConflictException">The key is already used, or a place does not exist.</exception>
    Task InsertAsync(Student student, CancellationToken cancellationToken);

    /// <returns>False if the student does not exist.</returns>
    /// <exception cref="ConflictException">A place does not exist.</exception>
    Task<bool> UpdateAsync(Student student, CancellationToken cancellationToken);

    /// <returns>False if the student does not exist.</returns>
    Task<bool> DeleteAsync(string mb, CancellationToken cancellationToken);
}
