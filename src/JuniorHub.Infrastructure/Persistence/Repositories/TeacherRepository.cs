using JuniorHub.Application.Teachers;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class TeacherRepository(JuniorHubDbContext db) : ITeacherRepository
{
    public async Task<TeacherProfileDto?> GetProfileAsync(Guid teacherId, CancellationToken cancellationToken)
    {
        var teacher = await db.Teachers.AsNoTracking().Include(t => t.User).Include(t => t.School)
            .SingleOrDefaultAsync(t => t.Id == teacherId, cancellationToken);
        return teacher is null
            ? null
            : new TeacherProfileDto(teacher.Id, teacher.User.FullName, Application.Common.Names.FirstName(teacher.User.FullName), teacher.User.Email,
                new TeacherSchoolDto(teacher.SchoolId, teacher.School.Name), teacher.SubjectList(), teacher.GradeList());
    }
}
