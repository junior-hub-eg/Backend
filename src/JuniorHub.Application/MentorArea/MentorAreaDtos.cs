using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.MentorArea;

public sealed record PersonRefDto(Guid Id, string Name, string? PhotoUrl);

/// <summary>A squad on My squads, the Overview and the search (design M1, M2).</summary>
/// <param name="State">Working, WaitingForReview, Late, Completed or ChangesRequested.</param>
/// <param name="Progress">Story points done in the running sprint, 0 to 100.</param>
/// <param name="ReviewDueUtc">Three days after the last member submitted, while the squad waits for the review.</param>
/// <param name="Warnings">Members with a warning (inactive or overdue tasks).</param>
public sealed record SquadRowDto(
    Guid Id,
    string Name,
    string ProjectTitle,
    string Level,
    string State,
    bool IsCurrent,
    string? SprintName,
    DateOnly? SprintStartDate,
    DateOnly? SprintEndDate,
    int? DaysLeft,
    decimal Progress,
    DateTime? SubmittedUtc,
    DateTime? ReviewDueUtc,
    DateTime? CompletedUtc,
    int MemberCount,
    int SubmittedCount,
    int Warnings,
    IReadOnlyList<PersonRefDto> Members,
    DateTime? AtRiskSinceUtc = null,
    IReadOnlyList<string>? RiskReasons = null);

// ---------- Overview (M1) ----------

/// <param name="Squads">Current squads.</param>
/// <param name="DueSoon">Reviews due in the next 24 hours.</param>
public sealed record OverviewStatsDto(
    int Squads, int LateSquads, int WaitingSquads,
    int Students, int StudentSquads,
    int Waiting, int Overdue,
    int DueSoon, string? DueSoonSquad, DateTime? DueSoonUtc,
    int Warnings, int WarningSquads,
    int SessionsThisWeek, DateTime? NextSessionUtc);

/// <summary>One line of "Needs action".</summary>
/// <param name="Kind">Submitted (review it), Inactive (a member moved no task), Unanswered (squad chat) or AdminReplied.</param>
/// <param name="Count">Submitted members, idle days, or unanswered messages.</param>
/// <param name="Total">The squad's members, for Submitted.</param>
public sealed record NeedsActionDto(
    string Kind, Guid? SquadId, string? SquadName, string? ProjectTitle, Guid? StudentId, string? StudentName, string? Role,
    int Count, int Total, DateTime? DueUtc, DateTime? AtUtc, Guid? ReportId);

/// <param name="Kind">ReviewDue, SprintEnds, GroupSession or OneToOne.</param>
/// <param name="Title">The squad's or the student's name.</param>
public sealed record WeekEventDto(string Kind, DateTime AtUtc, string Title, Guid? SquadId, Guid? SessionId, string? SprintName);

/// <param name="Kind">TaskMoved or Submitted.</param>
public sealed record SquadActivityDto(
    string Kind, Guid? StudentId, string? StudentName, string? PhotoUrl, Guid SquadId, string SquadName, string? TaskTitle, string? ToStatus, DateTime AtUtc);

public sealed record OverviewDto(
    OverviewStatsDto Stats, IReadOnlyList<NeedsActionDto> NeedsAction, IReadOnlyList<WeekEventDto> ThisWeek,
    IReadOnlyList<SquadRowDto> Squads, IReadOnlyList<SquadActivityDto> RecentActivity);

public sealed record MentorAreaBadgesDto(int WaitingReviews);

public sealed record SearchSquadDto(Guid Id, string Name, string ProjectTitle);

public sealed record SearchStudentDto(Guid Id, string FullName, string? PhotoUrl, string? SquadName);

public sealed record MentorAreaSearchDto(IReadOnlyList<SearchSquadDto> Squads, IReadOnlyList<SearchStudentDto> Students);

// ---------- Squad detail (M3) ----------

/// <param name="Warning">Inactive or Overdue, while the squad works.</param>
public sealed record MemberRowDto(
    Guid StudentId, string FullName, string? PhotoUrl, string Role, DateTime JoinedUtc, int TasksDone, int Points, bool Submitted,
    DateTime? LastActiveUtc, string? Warning, int IdleDays, int OverdueTasks);

/// <param name="Track">The role when every member has the same one, otherwise "Full-stack".</param>
public sealed record ProjectInfoDto(string Level, string Track, int Students, DateOnly? Starts, DateOnly? FinalReview, string? MonitorName);

public sealed record DeliverableDto(string Title, string Status);

/// <param name="Progress">Story points done, 0 to 100.</param>
public sealed record SprintDto(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, string Status, decimal Progress, int TasksDone, int TasksTotal);

/// <param name="DueDate">The deadline (2 Dec 2026); DaysLeft is negative once past.</param>
/// <param name="CanExtend">Late and not extended yet: the monitor may extend it once.</param>
public sealed record BoardTaskDto(
    Guid Id, Guid SprintId, string Title, string Status, int StoryPoints, Guid? AssigneeId, string? AssigneeName, string? AssigneePhotoUrl, string? Role,
    string? Description = null, DateOnly? DueDate = null, int? DaysLeft = null, bool IsLate = false, bool CanExtend = false, bool Extended = false,
    string? EvidenceUrl = null, string? EvidenceImageUrl = null, string? ReturnComment = null, string? BlockedReason = null, DateTime? BlockedUtc = null);

/// <param name="Status">Unknown, Reachable, Expired or NotReachable.</param>
public sealed record LinkRowDto(
    Guid Id, string Kind, string Url, Guid StudentId, string StudentName, string? PhotoUrl, DateTime UpdatedUtc, string Status, DateTime? CheckedUtc);

/// <param name="Status">Waiting, ChangesRequested or Approved.</param>
public sealed record ReviewRoundDto(
    int Round, DateOnly? PeriodStart, DateOnly? PeriodEnd, string Status, DateTime? SubmittedUtc, DateTime? DueUtc, DateTime? ReviewedUtc,
    decimal? AverageScore, string? Decision, string? Feedback);

/// <param name="AverageScore">The average of the latest scored round.</param>
public sealed record SquadReviewsDto(decimal? AverageScore, int? AverageRound, int Rounds, DateTime? NextDeadlineUtc, IReadOnlyList<ReviewRoundDto> Items);

/// <param name="Online">Signed in during the last 15 minutes.</param>
public sealed record ChatPersonDto(Guid Id, string Name, string? PhotoUrl, string Role, bool IsMonitor, bool Online);

public sealed record DelayDto(Guid Id, Guid? SprintId, string? SprintName, string Reason, string? Note, DateTime CreatedUtc);

public sealed record DateChangeDto(Guid Id, DateOnly CurrentEndDate, DateOnly ProposedEndDate, string Reason, string Status, DateTime CreatedUtc);

public sealed record SquadDetailDto(
    SquadRowDto Squad,
    string ProjectDescription,
    IReadOnlyList<string> Goals,
    IReadOnlyList<string> TechStack,
    IReadOnlyList<DeliverableDto> Deliverables,
    ProjectInfoDto Info,
    IReadOnlyList<MemberRowDto> Members,
    IReadOnlyList<SprintDto> Sprints,
    IReadOnlyList<BoardTaskDto> Board,
    IReadOnlyList<LinkRowDto> Links,
    SquadReviewsDto Reviews,
    IReadOnlyList<ChatPersonDto> Participants,
    DateChangeDto? PendingDateChange,
    IReadOnlyList<DelayDto> Delays);

// ---------- Review sheet (M4) ----------

public sealed record WorkLinkRefDto(string Kind, string Url);

public sealed record MemberWorkDto(Guid StudentId, string FullName, string? PhotoUrl, string Role, int TasksDone, IReadOnlyList<WorkLinkRefDto> Links);

/// <param name="Status">NotStarted, InProgress or Done.</param>
public sealed record StudentReviewDto(
    Guid StudentId, string FullName, string? PhotoUrl, string Role, string Status,
    int? QualityOfWork, int? DeliveredOnTime, int? Teamwork, int? Communication, int? RoleSkills, decimal? Overall,
    string? Strengths, string? ToImprove, bool ShareWithStudent);

/// <param name="ReadOnly">A past round, or the squad does not wait for a review.</param>
public sealed record ReviewSheetDto(
    Guid SquadId, string SquadName, string ProjectTitle, string ProjectDescription, string Level, int Round, bool ReadOnly,
    DateTime? SubmittedUtc, DateTime? DueUtc, int TasksDone, int TasksTotal, int PointsDone, int PointsTotal,
    IReadOnlyList<MemberWorkDto> Work, IReadOnlyList<StudentReviewDto> Students, string? Decision, string? Feedback);

public sealed record SaveStudentReviewRequest(
    int? QualityOfWork, int? DeliveredOnTime, int? Teamwork, int? Communication, int? RoleSkills, string? Strengths, string? ToImprove,
    bool? ShareWithStudent, bool? Done);

public sealed record SaveReviewDraftRequest(ReviewDecision? Decision, string? Feedback);

// ---------- Reviews page (M4) ----------

public sealed record WaitingReviewDto(Guid SquadId, string SquadName, string ProjectTitle, string Level, int Submitted, int Members, DateTime SubmittedUtc, DateTime DueUtc);

/// <param name="Done">Students whose review is marked done.</param>
public sealed record DraftReviewDto(Guid SquadId, string SquadName, string ProjectTitle, int Round, int Done, int Total, DateTime UpdatedUtc);

public sealed record StudentReviewRowDto(
    Guid SquadId, string SquadName, int Round, Guid StudentId, string StudentName, string? PhotoUrl, string Role, decimal? Overall, bool Shared,
    DateTime SubmittedUtc);

/// <param name="DaysToReview">From the submission to the review, when the submission time is known.</param>
public sealed record HistoryReviewDto(
    Guid SquadId, string SquadName, string ProjectTitle, int Round, string Decision, decimal? AverageScore, DateTime ReviewedUtc, double? DaysToReview);

/// <param name="Month">yyyy-MM.</param>
public sealed record MonthTurnaroundDto(string Month, double? AverageDays, int Reviews);

/// <param name="OnTimePercent">Reviews done within the three days, of the ones whose submission time is known.</param>
public sealed record TurnaroundDto(double? AverageDays, int ThisMonth, int? OnTimePercent, IReadOnlyList<MonthTurnaroundDto> Months);

public sealed record ReviewsPageDto(
    IReadOnlyList<WaitingReviewDto> Waiting, IReadOnlyList<DraftReviewDto> Drafts, IReadOnlyList<StudentReviewRowDto> StudentReviews,
    IReadOnlyList<HistoryReviewDto> History, TurnaroundDto Turnaround);

// ---------- Header actions ----------

public sealed record MarkLateRequest(DelayReason? Reason, string? Note);

/// <param name="ProposedEndDate">yyyy-MM-dd.</param>
public sealed record ProposeDateChangeRequest(DateOnly? ProposedEndDate, string? Reason);

public sealed record SendMentorReportRequest(Guid? SquadId, Guid? StudentId, MentorReportCategory? Category, string? Message);

/// <param name="Status">Open or Answered.</param>
public sealed record MentorReportDto(
    Guid Id, Guid MentorId, string MentorName, Guid? SquadId, string? SquadName, Guid? StudentId, string? StudentName, string Category,
    string Message, DateTime CreatedUtc, string Status, string? AdminReply, DateTime? RepliedUtc);

public sealed record ReplyMentorReportRequest(string? Reply);

/// <summary>A date change the admin decides on.</summary>
public sealed record DateChangeRowDto(
    Guid Id, Guid SquadId, string SquadName, Guid MentorId, string MentorName, string SprintName, DateOnly CurrentEndDate, DateOnly ProposedEndDate,
    string Reason, string Status, DateTime CreatedUtc, DateTime? DecidedUtc, string? DecisionNote);

public sealed record DecideDateChangeRequest(string? Note);

public sealed record SquadChatSendRequest(string? Body);
