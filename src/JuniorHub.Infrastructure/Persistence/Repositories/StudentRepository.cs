using JuniorHub.Application.Students;
using JuniorHub.Domain.People;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class StudentRepository(JuniorHubDbContext db) : IStudentRepository
{
    public Task<Student?> GetWithUserAndSchoolAsync(Guid id, CancellationToken cancellationToken) =>
        db.Students.Include(s => s.User).Include(s => s.School).SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<bool> HasActiveTrackAsync(Guid id, CancellationToken cancellationToken) =>
        db.Students.AnyAsync(s => s.Id == id && s.ActiveTrackId != null, cancellationToken);

    public void Add(Student student) => db.Students.Add(student);
}
