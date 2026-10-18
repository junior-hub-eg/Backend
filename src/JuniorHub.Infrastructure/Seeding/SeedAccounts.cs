using JuniorHub.Application.Common;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.People;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>A team member's own login, loaded with the demo seed (Seed:Accounts). The password is never committed.</summary>
public sealed class SeedAccount
{
    public string? Email { get; init; }
    public string? FullName { get; init; }
    public string? Password { get; init; }
    /// <summary>Role in the demo squad (Code Hunters). UIUX by default.</summary>
    public SquadRole Role { get; init; } = SquadRole.UIUX;
}

/// <summary>
/// Adds the Seed:Accounts logins to a built seed, set up like the demo student: a Grade 9 student of the demo school,
/// in the demo squad with tasks of its own in the active sprint, no track yet (so Courses starts with Find your track).
/// </summary>
internal static class SeedAccounts
{
    private const int Grade = 9;
    private const string ClassName = "9A";

    private static readonly (string Title, int Points, SquadTaskStatus Status)[] Tasks =
    [
        ("Design the app icon", 2, SquadTaskStatus.Done),
        ("Design the sign-up screens", 3, SquadTaskStatus.Review),
        ("Design the event reminder email", 2, SquadTaskStatus.ToDo),
    ];

    public static void Add(DemoSeed seed, IEnumerable<SeedAccount> accounts, Func<string, string> hash, XpOptions xp, DateTime nowUtc)
    {
        var sprint = seed.Sprints.Single(s => s.SquadId == seed.DemoSquadId && s.Status == SprintStatus.Active);

        foreach (var account in accounts)
        {
            if (string.IsNullOrWhiteSpace(account.Email) || string.IsNullOrWhiteSpace(account.Password)) continue;
            var email = User.NormalizeEmail(account.Email);
            if (seed.Users.Any(u => u.Email == email)) continue;

            var id = SeedIds.For("user", email);
            var fullName = string.IsNullOrWhiteSpace(account.FullName) ? email.Split('@')[0] : account.FullName.Trim();
            seed.Users.Add(new User(id, email, hash(account.Password), fullName, nowUtc.AddDays(-30)));
            var student = new Student(id, seed.SchoolId, Grade, ClassName, SeedIds.For("student-ref", email));
            seed.Students.Add(student);
            seed.SquadMembers.Add(new SquadMember
            {
                Id = SeedIds.For("squad-member", id.ToString()),
                SquadId = seed.DemoSquadId,
                StudentId = id,
                Role = account.Role,
                JoinedUtc = nowUtc.AddDays(-21),
            });

            var order = seed.SquadTasks.Where(t => t.SprintId == sprint.Id).Select(t => t.SortOrder).DefaultIfEmpty().Max();
            foreach (var (title, points, status) in Tasks)
            {
                var task = new SquadTask
                {
                    Id = SeedIds.For("squad-task", $"{email}/{title}"),
                    SprintId = sprint.Id,
                    AssigneeStudentId = id,
                    Title = title,
                    StoryPoints = points,
                    SortOrder = ++order,
                };
                var when = status == SquadTaskStatus.Done ? nowUtc.AddHours(-30) : nowUtc.AddDays(-5);
                task.SeedStatus(status, when);
                seed.SquadTasks.Add(task);
                if (status != SquadTaskStatus.Done) continue;
                seed.XpTransactions.Add(student.AwardXp(XpReason.TaskDone, task.Id, xp.TaskDone, when));
                seed.ActivityEvents.Add(new ActivityEvent(id, seed.SchoolId, ActivityType.TaskDone, $"Finished the task {title}", task.Id, when));
            }
        }
    }
}
