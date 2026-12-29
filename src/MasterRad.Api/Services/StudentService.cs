using MasterRad.Api.Dtos;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;
using MasterRad.Api.Repositories;

namespace MasterRad.Api.Services;

// Keys are trimmed because SQL Server ignores trailing spaces when comparing them and MongoDB does not.
public class StudentService(IStudentRepository repository)
{
    public Task<IReadOnlyList<StudentDetails>> GetAllAsync(CancellationToken cancellationToken) =>
        repository.GetAllAsync(cancellationToken);

    public async Task<StudentDetails> GetByIdAsync(string mb, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(mb.Trim(), cancellationToken) ?? throw NotFound(mb);

    public async Task<Student> CreateAsync(CreateStudentRequest request, CancellationToken cancellationToken)
    {
        var student = ToModel(request.Mb, request);
        await repository.InsertAsync(student, cancellationToken);
        return student;
    }

    public async Task UpdateAsync(string mb, UpdateStudentRequest request, CancellationToken cancellationToken)
    {
        if (!await repository.UpdateAsync(ToModel(mb, request), cancellationToken))
        {
            throw NotFound(mb);
        }
    }

    public async Task DeleteAsync(string mb, CancellationToken cancellationToken)
    {
        if (!await repository.DeleteAsync(mb.Trim(), cancellationToken))
        {
            throw NotFound(mb);
        }
    }

    private static Student ToModel(string mb, UpdateStudentRequest request) => new(
        mb.Trim(),
        request.BrojIndeksa,
        request.Ime,
        request.Prezime,
        request.Adresa,
        request.PttBrojPrebivaliste.Trim(),
        string.IsNullOrWhiteSpace(request.PttBrojRodnoMesto) ? null : request.PttBrojRodnoMesto.Trim());

    private static NotFoundException NotFound(string mb) => new($"Student '{mb}' does not exist.");
}
