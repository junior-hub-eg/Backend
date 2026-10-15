using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Api;

public sealed class AppUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastLoginUtc { get; set; }
    public StudentProfile? Student { get; set; }
}

public sealed class School
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? City { get; set; }
    public string Country { get; set; } = "EG";
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<StudentProfile> Students { get; set; } = new List<StudentProfile>();
}

public sealed class StudentProfile
{
    public Guid Id { get; set; }
    public Guid SchoolId { get; set; }
    public School School { get; set; } = null!;
    public int Grade { get; set; }
    public string ClassName { get; set; } = "";
    public Guid StudentRef { get; set; }
    public Guid? ActiveTrackId { get; set; }
    public int TotalXp { get; set; }
    public int StreakDays { get; set; }
    public DateOnly? LastActiveDate { get; set; }
}

public sealed class LearningTrack
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
}

public sealed class LearningLesson
{
    public Guid Id { get; set; }
    public Guid TrackId { get; set; }
    public string Title { get; set; } = "";
    public int Order { get; set; }
    public string? VideoUrl { get; set; }
    public int DurationMinutes { get; set; }
}

public sealed class MentorProfile
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = "";
    public string Specialty { get; set; } = "";
    public string Bio { get; set; } = "";
}

public sealed class StudentMentor
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public Guid MentorId { get; set; }
    public DateTimeOffset StartedUtc { get; set; }
    public DateTimeOffset? EndedUtc { get; set; }
}

public sealed class Squad
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Track { get; set; } = "";
    public string SprintName { get; set; } = "";
    public DateTimeOffset SprintEndsUtc { get; set; }
}

public sealed class SquadMember
{
    public Guid Id { get; set; }
    public Guid SquadId { get; set; }
    public Guid StudentId { get; set; }
}

public sealed class SprintTask
{
    public Guid Id { get; set; }
    public Guid SquadId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "ToDo";
    public int Points { get; set; }
    public Guid? AssignedStudentId { get; set; }
}

public sealed class DemoJob
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Company { get; set; } = "";
    public string Track { get; set; } = "";
    public string Description { get; set; } = "";
}

public sealed class JobApplication
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public Guid JobId { get; set; }
    public string Status { get; set; } = "Applied";
    public int? Score { get; set; }
    public DateTimeOffset AppliedUtc { get; set; }
}

public sealed class StudentActivity
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public string Kind { get; set; } = "";
    public Guid ItemId { get; set; }
    public DateTimeOffset CompletedUtc { get; set; }
}

public sealed class XpTransaction
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public string Reason { get; set; } = "";
    public Guid SourceId { get; set; }
    public int Points { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
}

public sealed class AuthDbContext(DbContextOptions<AuthDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<School> Schools => Set<School>();
    public DbSet<StudentProfile> Students => Set<StudentProfile>();
    public DbSet<LearningTrack> LearningTracks => Set<LearningTrack>();
    public DbSet<LearningLesson> LearningLessons => Set<LearningLesson>();
    public DbSet<MentorProfile> Mentors => Set<MentorProfile>();
    public DbSet<StudentMentor> StudentMentors => Set<StudentMentor>();
    public DbSet<Squad> Squads => Set<Squad>();
    public DbSet<SquadMember> SquadMembers => Set<SquadMember>();
    public DbSet<SprintTask> SprintTasks => Set<SprintTask>();
    public DbSet<DemoJob> DemoJobs => Set<DemoJob>();
    public DbSet<JobApplication> JobApplications => Set<JobApplication>();
    public DbSet<StudentActivity> StudentActivities => Set<StudentActivity>();
    public DbSet<XpTransaction> XpTransactions => Set<XpTransaction>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<AppUser>(entity =>
        {
            entity.Property(u => u.FullName).HasMaxLength(120).IsRequired();
            entity.HasIndex(u => u.Email).IsUnique();
        });
        builder.Entity<StudentProfile>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.HasIndex(s => s.StudentRef).IsUnique();
            entity.HasOne<AppUser>().WithOne(u => u.Student).HasForeignKey<StudentProfile>(s => s.Id).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(s => s.School).WithMany(s => s.Students).HasForeignKey(s => s.SchoolId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(s => s.ClassName).HasMaxLength(20).IsRequired();
        });
        builder.Entity<School>(entity => entity.Property(s => s.Name).HasMaxLength(160).IsRequired());
        builder.Entity<LearningTrack>().HasIndex(x => x.Name).IsUnique();
        builder.Entity<LearningTrack>().Property(x => x.Name).HasMaxLength(80).IsRequired();
        builder.Entity<LearningLesson>().HasIndex(x => new { x.TrackId, x.Order }).IsUnique();
        builder.Entity<MentorProfile>().Property(x => x.FullName).HasMaxLength(120).IsRequired();
        builder.Entity<StudentMentor>().HasIndex(x => new { x.StudentId, x.EndedUtc });
        builder.Entity<SquadMember>().HasIndex(x => x.StudentId).IsUnique();
        builder.Entity<SprintTask>().Property(x => x.Status).HasMaxLength(20).IsRequired();
        builder.Entity<JobApplication>().HasIndex(x => new { x.StudentId, x.JobId }).IsUnique();
        builder.Entity<StudentActivity>().HasIndex(x => new { x.StudentId, x.Kind, x.ItemId }).IsUnique();
        builder.Entity<XpTransaction>().HasIndex(x => new { x.StudentId, x.Reason, x.SourceId }).IsUnique();
    }
}
