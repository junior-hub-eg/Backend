using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// The mentor area's demo data (design of 26 Oct 2026): each project's goals, tech stack and deliverables, three earlier
/// one-week sprints of the running squads, per-student reviews of the reviewed projects (and of a first round that asked
/// for changes), a squad marked late, and a short group chat in every running squad.
/// </summary>
internal sealed partial class DemoSeedBuilder
{
    private static readonly string[] GoalTemplates =
    [
        "Let users reach the main feature of {0} from one clear dashboard",
        "Ship a mobile layout that stays in sync with the website",
        "Keep every page fast and easy to use for students",
        "Deliver tested, documented code that is ready for a live demo",
    ];

    private static readonly string[][] Stacks =
    [
        ["Next.js", "React Native", "Node.js", "PostgreSQL", "Figma"],
        ["React", ".NET", "SQL Server", "Figma", "Jest"],
        ["Vue", "Python", "FastAPI", "SQLite", "Figma"],
        ["Flutter", "Firebase", "Node.js", "Figma", "Postman"],
    ];

    private static readonly string[] DeliverableTemplates =
    [
        "Responsive {0} website",
        "Accounts and sign in",
        "Core feature of {0}",
        "Mobile app MVP",
        "Admin dashboard",
        "Final demo and documentation",
    ];

    private static readonly (bool FromMonitor, string Text)[] SquadChat =
    [
        (false, "The design file is updated with the new screens. Handoff notes are in the comments."),
        (false, "The API is merged. You can start the next flow now."),
        (true, "Nice work this sprint. Please keep your work links up to date until the review is done."),
        (false, "One of our preview links expired. I will regenerate it today."),
        (false, "Can we have a short call before the next deadline?"),
    ];

    private static readonly (string Strengths, string ToImprove)[] ReviewTexts =
    [
        ("Strong visual work and a clean handoff to the developers. Delivered every sprint on time.", "Document design decisions on the board so the team can follow them."),
        ("Clear, readable code and helpful reviews of teammates' work.", "Split big tasks into smaller ones so progress is easier to see."),
        ("Reliable and calm under pressure; the demo ran without errors.", "Write a few more tests before the final submission."),
        ("Great communication in the squad chat and stand-ups.", "Share links earlier so the monitor can check them before the review."),
    ];

    private void AddMentorAreaHistory()
    {
        var content = _content.Squads;
        var byKey = content.Squads.ToDictionary(s => SeedIds.For("squad", s.Key));
        var members = _seed.SquadMembers.ToLookup(m => m.SquadId);
        foreach (var (squad, index) in _seed.Squads.Select((s, i) => (s, i)))
        {
            squad.Goals = string.Join('\n', GoalTemplates.Select(g => string.Format(g, squad.ProjectTitle)));
            squad.TechStack = string.Join(',', Stacks[index % Stacks.Length]);
            var team = members[squad.Id].ToList();
            var completed = squad.ProjectStatus == ProjectStatus.Completed;
            var submitted = squad.ProjectStatus == ProjectStatus.InReview;
            var active = _seed.Sprints.FirstOrDefault(s => s.SquadId == squad.Id && s.Status == SprintStatus.Active);
            var progress = active is null ? 1.0 : Progress(active);

            for (var d = 0; d < DeliverableTemplates.Length; d++)
            {
                var share = (d + 1.0) / DeliverableTemplates.Length;
                _seed.ProjectDeliverables.Add(new ProjectDeliverable(squad.Id, string.Format(DeliverableTemplates[d], squad.ProjectTitle), d + 1)
                {
                    Id = SeedIds.For("deliverable", $"{squad.Id}/{d + 1}"),
                    Status = completed || submitted || share <= progress ? SquadTaskStatus.Done
                        : share - 1.0 / DeliverableTemplates.Length <= progress ? SquadTaskStatus.InProgress : SquadTaskStatus.ToDo,
                });
            }

            if (active is not null) AddEarlierSprints(squad, active, team);
            if (completed) AddApprovedRound(squad, team, index);
            if (byKey.GetValueOrDefault(squad.Id) is { } s)
            {
                if (s.ChangesRequestedBefore) AddChangesRequestedRound(squad, team);
                if (s.Submitted) AddRoundInProgress(squad, team, s.ChangesRequestedBefore ? 2 : 1);
                if (s.Late && active is not null && squad.MonitorId is { } monitor)
                    _seed.SquadDelays.Add(new SquadDelay(squad.Id, active.Id, monitor, DelayReason.TechnicalBlock,
                        "The backend API is blocked by a database problem.", _now.AddDays(-1))
                    {
                        Id = SeedIds.For("squad-delay", $"{squad.Id}/{active.Id}"),
                    });
            }
            // Not in the demo student's squad, whose chat the demo starts empty.
            if (!completed && squad.Id != _seed.DemoSquadId && squad.MonitorId is { } monitorId && team.Count > 0) AddSquadChat(squad, monitorId, team);
        }
    }

    private double Progress(Sprint sprint)
    {
        var tasks = _seed.SquadTasks.Where(t => t.SprintId == sprint.Id).ToList();
        var total = tasks.Sum(t => t.StoryPoints);
        return total == 0 ? 0 : (double)tasks.Where(t => t.Status == SquadTaskStatus.Done).Sum(t => t.StoryPoints) / total;
    }

    /// <summary>Sprints 01–03 of one week each before the running sprint, every task done, so the timeline and reports have a history.</summary>
    private void AddEarlierSprints(Squad squad, Sprint active, List<SquadMember> team)
    {
        if (team.Count == 0) return;
        var generic = _content.Squads.GenericTasks;
        for (var n = 1; n <= 3; n++)
        {
            var start = active.StartDate.AddDays(-7 * (4 - n));
            var sprint = new Sprint
            {
                Id = SeedIds.For("sprint", $"{squad.Id}/Sprint 0{n}"),
                SquadId = squad.Id,
                Name = $"Sprint 0{n}",
                StartDate = start,
                EndDate = start.AddDays(6),
                Status = SprintStatus.Closed,
            };
            _seed.Sprints.Add(sprint);
            foreach (var (t, i) in generic.Select((t, i) => (t, i)))
            {
                var task = new SquadTask
                {
                    Id = SeedIds.For("squad-task", $"{squad.Id}/sprint-{n}/{i + 1}"),
                    SprintId = sprint.Id,
                    AssigneeStudentId = team[(i + n) % team.Count].StudentId,
                    Title = t.Title,
                    StoryPoints = t.StoryPoints,
                    SortOrder = i + 1,
                };
                task.SeedStatus(SquadTaskStatus.Done, start.AddDays(1 + i % 6).ToDateTime(new TimeOnly(15, 0), DateTimeKind.Utc));
                _seed.SquadTasks.Add(task);
            }
        }
    }

    /// <summary>The completed project's scored round: the existing approval gets the round's average and submission time.</summary>
    private void AddApprovedRound(Squad squad, List<SquadMember> team, int index)
    {
        if (squad.MonitorId is not { } monitor || _seed.SquadReviews.FirstOrDefault(r => r.SquadId == squad.Id) is not { } approval) return;
        var reviewed = approval.CreatedUtc;
        var scores = AddStudentReviews(squad, team, monitor, 1, reviewed, index, done: team.Count, submitted: true);
        _seed.SquadReviews.Remove(approval);
        _seed.SquadReviews.Add(new SquadReview(squad.Id, monitor, ReviewDecision.Approved, approval.Feedback, reviewed)
        {
            Id = approval.Id,
            Round = 1,
            AverageScore = scores,
            SubmittedUtc = reviewed.AddDays(-1 - index % 3),
        });
    }

    /// <summary>A first round, two weeks ago, that asked for changes (design M3 "Reviews": round 2 waits).</summary>
    private void AddChangesRequestedRound(Squad squad, List<SquadMember> team)
    {
        if (squad.MonitorId is not { } monitor) return;
        var reviewed = _now.AddDays(-14);
        var average = AddStudentReviews(squad, team, monitor, 1, reviewed, 3, done: team.Count, submitted: true, low: true);
        _seed.SquadReviews.Add(new SquadReview(squad.Id, monitor, ReviewDecision.ChangesRequested,
            "Good start. The main flow works, but the mobile screens are missing and two links do not open. Fix these and submit again.", reviewed)
        {
            Id = SeedIds.For("squad-review", $"{squad.Id}/1"),
            Round = 1,
            AverageScore = average,
            SubmittedUtc = reviewed.AddDays(-2),
        });
    }

    /// <summary>The waiting round: the monitor already scored some students (a draft on the Reviews page).</summary>
    private void AddRoundInProgress(Squad squad, List<SquadMember> team, int round)
    {
        if (squad.MonitorId is not { } monitor || team.Count < 3) return;
        AddStudentReviews(squad, team.Take(3).ToList(), monitor, round, _now.AddHours(-3), 0, done: 2, submitted: false);
    }

    /// <summary>Reviews of the given members in one round; returns the average overall score.</summary>
    private decimal? AddStudentReviews(Squad squad, List<SquadMember> team, Guid monitor, int round, DateTime when, int seed, int done, bool submitted, bool low = false)
    {
        var overall = new List<decimal>();
        foreach (var (member, i) in team.Select((m, i) => (m, i)))
        {
            var review = new StudentReview(squad.Id, member.StudentId, monitor, round, when.AddMinutes(-10 * i))
            {
                Id = SeedIds.For("student-review", $"{squad.Id}/{round}/{member.StudentId}"),
            };
            int Score(int k) => Math.Clamp((low ? 3 : 4) + ((i + k + seed) % 3 == 0 ? 1 : 0) - ((i * 3 + k + seed) % 5 == 0 ? 1 : 0), 1, 5);
            var text = ReviewTexts[(i + seed) % ReviewTexts.Length];
            var isDone = i < done;
            review.Save(Score(0), Score(1), Score(2), Score(3), isDone ? Score(4) : null, text.Strengths, isDone ? text.ToImprove : null,
                true, isDone, when.AddMinutes(-10 * i));
            if (submitted) review.Submit(when);
            if (review.Overall is { } o) overall.Add(o);
            _seed.StudentReviews.Add(review);
        }
        return overall.Count == 0 ? null : Math.Round(overall.Average(), 1);
    }

    /// <summary>A short group chat: yesterday and today, the monitor once, and the last two messages from students.</summary>
    private void AddSquadChat(Squad squad, Guid monitor, List<SquadMember> team)
    {
        for (var m = 0; m < SquadChat.Length; m++)
        {
            var (fromMonitor, text) = SquadChat[m];
            _seed.SquadChatMessages.Add(new SquadChatMessage
            {
                Id = SeedIds.For("squad-chat", $"{squad.Id}/{m + 1}"),
                SquadId = squad.Id,
                SenderId = fromMonitor ? monitor : team[m % team.Count].StudentId,
                Body = text,
                SentUtc = _now.AddHours(-26 + m * 6),
            });
        }
    }
}
