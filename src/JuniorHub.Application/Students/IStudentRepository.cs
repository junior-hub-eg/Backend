using JuniorHub.Domain.People;

namespace JuniorHub.Application.Students;

public interface IStudentRepository
{
    /// <summary>The student with <see cref="Student.User"/> and <see cref="Student.School"/> loaded.</summary>
    Task<Student?> GetWithUserAndSchoolAsync(Guid id, CancellationToken cancellationToken);

    void Add(Student student);
}
