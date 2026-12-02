using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.MentorArea;

/// <summary>Turns squad snapshots into what the mentor pages show.</summary>
internal static class MentorAreaViews
{
    public static SquadRowDto Row(SquadSnapshot squad, DateTime nowUtc, DateOnly today)
    {
        var sprint = MentorAreaRules.ActiveSprint(squad);
        var current = squad.Status != ProjectStatus.Completed;
        return new SquadRowDto(
            squad.Id, squad.Name, squad.ProjectTitle, squad.Level.ToString(), MentorAreaRules.State(squad, today), current,
            sprint?.Name, sprint?.StartDate, sprint?.EndDate,
            sprint is null || !current ? null : Math.Max(0, sprint.EndDate.DayNumber - today.DayNumber),
            squad.Status == ProjectStatus.Completed ? 100 : MentorAreaRules.Progress(sprint),
            MentorAreaRules.SubmittedUtc(squad), MentorAreaRules.ReviewDueUtc(squad), squad.CompletedUtc,
            squad.Members.Count, squad.Members.Count(m => m.SubmittedUtc is not null),
            squad.Members.Count(m => MentorAreaRules.Warning(squad, m, nowUtc, today) is not null),
            squad.Members.Select(m => new PersonRefDto(m.StudentId, m.FullName, m.PhotoUrl)).ToList(),
            current ? squad.AtRiskSinceUtc : null, current ? Interns.SquadRisk.Parse(squad.RiskReasons) : []);
    }

    public static SquadDetailDto Detail(
        SquadSnapshot squad, IReadOnlyDictionary<int, decimal?> roundScores, DateTime nowUtc, DateOnly today, Func<Guid, string>? evidenceImageUrl = null)
    {
        var tasks = squad.Sprints.SelectMany(s => s.Tasks).ToList();
        var names = squad.Members.ToDictionary(m => m.StudentId);
        var members = squad.Members.Select(m =>
        {
            var mine = tasks.Where(t => t.AssigneeId == m.StudentId && t.Status == SquadTaskStatus.Done).ToList();
            var warning = MentorAreaRules.Warning(squad, m, nowUtc, today);
            return new MemberRowDto(m.StudentId, m.FullName, m.PhotoUrl, m.Role.ToString(), m.JoinedUtc, mine.Count, mine.Sum(t => t.StoryPoints),
                m.SubmittedUtc is not null, MentorAreaRules.LastActiveUtc(squad, m), warning?.Kind, warning?.IdleDays ?? 0, warning?.OverdueTasks ?? 0);
        }).ToList();

        var roles = squad.Members.Select(m => m.Role).Distinct().ToList();
        var sprints = squad.Sprints.OrderBy(s => s.StartDate).ToList();
        var info = new ProjectInfoDto(squad.Level.ToString(), roles.Count == 1 ? roles[0].ToString() : "Full-stack", squad.Members.Count,
            sprints.FirstOrDefault()?.StartDate, sprints.LastOrDefault()?.EndDate, squad.MonitorName);

        var board = tasks.Select(t =>
        {
            var who = t.AssigneeId is { } id ? names.GetValueOrDefault(id) : null;
            DateOnly? due = t.DueUtc is { } d ? DateOnly.FromDateTime(d) : null;
            var late = t.DueUtc is { } dueUtc && nowUtc > dueUtc && t.Status is SquadTaskStatus.ToDo or SquadTaskStatus.InProgress;
            return new BoardTaskDto(t.Id, squad.Sprints.First(s => s.Tasks.Contains(t)).Id, t.Title, t.Status.ToString(), t.StoryPoints,
                t.AssigneeId, who?.FullName, who?.PhotoUrl, who?.Role.ToString(),
                t.Description, due, due is { } day ? day.DayNumber - DateOnly.FromDateTime(nowUtc).DayNumber : null, late, late && !t.ExtensionUsed,
                t.ExtensionUsed, t.EvidenceUrl, t.EvidenceImagePath is not null && evidenceImageUrl is not null ? evidenceImageUrl(t.Id) : null,
                t.ReturnComment, t.BlockedReason, t.BlockedUtc);
        }).ToList();

        var links = squad.Links.OrderByDescending(l => l.UpdatedUtc).Select(l =>
        {
            var who = names.GetValueOrDefault(l.StudentId);
            return new LinkRowDto(l.Id, l.Kind.ToString(), l.Url, l.StudentId, who?.FullName ?? "Former member", who?.PhotoUrl, l.UpdatedUtc,
                l.CheckStatus.ToString(), l.CheckedUtc);
        }).ToList();

        var participants = new List<ChatPersonDto>();
        if (squad.MonitorName is { } monitor) participants.Add(new ChatPersonDto(Guid.Empty, monitor, null, "Monitor", true, true));
        participants.AddRange(squad.Members.Select(m => new ChatPersonDto(m.StudentId, m.FullName, m.PhotoUrl, m.Role.ToString(), false,
            m.LastSeenUtc is { } seen && nowUtc - seen < TimeSpan.FromMinutes(15))));

        var sprintNames = squad.Sprints.ToDictionary(s => s.Id, s => s.Name);
        return new SquadDetailDto(
            Row(squad, nowUtc, today),
            squad.ProjectDescription,
            Lines(squad.Goals),
            squad.TechStack.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            squad.Deliverables.Select(d => new DeliverableDto(d.Title, d.Status.ToString())).ToList(),
            info,
            members,
            sprints.Select(s => Sprint(s)).ToList(),
            board,
            links,
            Reviews(squad, roundScores),
            participants,
            squad.PendingDateChange is { } change
                ? new DateChangeDto(change.Id, change.CurrentEndDate, change.ProposedEndDate, change.Reason, "Pending", change.CreatedUtc) : null,
            squad.Delays.OrderByDescending(d => d.CreatedUtc).Select(d => new DelayDto(d.Id, d.SprintId,
                d.SprintId is { } sid ? sprintNames.GetValueOrDefault(sid) : null, d.Reason.ToString(), d.Note, d.CreatedUtc)).ToList());
    }

    public static SprintDto Sprint(SprintSnapshot s) =>
        new(s.Id, s.Name, s.StartDate, s.EndDate, s.Status.ToString(), MentorAreaRules.Progress(s),
            s.Tasks.Count(t => t.Status == SquadTaskStatus.Done), s.Tasks.Count);

    /// <summary>The review rounds, newest first; the round waiting for the mentor comes first.</summary>
    public static SquadReviewsDto Reviews(SquadSnapshot squad, IReadOnlyDictionary<int, decimal?> roundScores)
    {
        var start = squad.Sprints.Min(s => (DateOnly?)s.StartDate);
        var items = new List<ReviewRoundDto>();
        var done = squad.Reviews.OrderBy(r => r.Round).ThenBy(r => r.CreatedUtc).ToList();
        if (squad.Status == ProjectStatus.InReview)
            items.Add(new ReviewRoundDto(done.Count + 1, start, MentorAreaRules.ActiveSprint(squad)?.EndDate, "Waiting",
                MentorAreaRules.SubmittedUtc(squad), MentorAreaRules.ReviewDueUtc(squad), null, roundScores.GetValueOrDefault(done.Count + 1), null, null));
        foreach (var r in Enumerable.Reverse(done))
            items.Add(new ReviewRoundDto(r.Round, start, DateOnly.FromDateTime(r.CreatedUtc), r.Decision.ToString(), r.SubmittedUtc, null, r.CreatedUtc,
                r.AverageScore ?? roundScores.GetValueOrDefault(r.Round), r.Decision.ToString(), r.Feedback));
        var scored = done.LastOrDefault(r => (r.AverageScore ?? roundScores.GetValueOrDefault(r.Round)) is not null);
        return new SquadReviewsDto(scored is null ? null : scored.AverageScore ?? roundScores.GetValueOrDefault(scored.Round), scored?.Round,
            items.Count, MentorAreaRules.ReviewDueUtc(squad), items);
    }

    public static StudentReviewDto StudentReview(MemberSnapshot member, StudentReview? review) =>
        review is null
            ? new StudentReviewDto(member.StudentId, member.FullName, member.PhotoUrl, member.Role.ToString(), "NotStarted",
                null, null, null, null, null, null, null, null, true)
            : new StudentReviewDto(member.StudentId, member.FullName, member.PhotoUrl, member.Role.ToString(), review.IsDone ? "Done" : "InProgress",
                review.QualityOfWork, review.DeliveredOnTime, review.Teamwork, review.Communication, review.RoleSkills, review.Overall,
                review.Strengths, review.ToImprove, review.ShareWithStudent);

    /// <summary>The round the squad is waiting for, or the last one; 1 for a squad never reviewed.</summary>
    public static int CurrentRound(SquadSnapshot squad) =>
        squad.Status == ProjectStatus.InReview || squad.Reviews.Count == 0 ? squad.Reviews.Count + 1 : squad.Reviews.Max(r => r.Round);

    private static IReadOnlyList<string> Lines(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
