using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Discovery;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Learning;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Recruitment;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>Every row of the demo seed, built in memory by <see cref="DemoSeedBuilder"/> before it is saved.</summary>
internal sealed class DemoSeed
{
    public Guid SchoolId { get; set; }
    public Guid DemoStudentId { get; set; }
    public Guid DemoSquadId { get; set; }

    // Content
    public List<School> Schools { get; } = [];
    public List<Track> Tracks { get; } = [];
    public List<TrackVideo> TrackVideos { get; } = [];
    public List<TrackQuizQuestion> TrackQuizQuestions { get; } = [];
    public List<Module> Modules { get; } = [];
    public List<Lesson> Lessons { get; } = [];
    public List<LessonQuestion> LessonQuestions { get; } = [];
    public List<LevelExamAttempt> LevelExamAttempts { get; } = [];
    public List<SchoolLesson> SchoolLessons { get; } = [];
    public List<Badge> Badges { get; } = [];
    public List<LessonLink> LessonLinks { get; } = [];
    public List<Mentor> Mentors { get; } = [];
    public List<JobPosting> JobPostings { get; } = [];
    public List<RecruitmentQuestion> RecruitmentQuestions { get; } = [];

    // People and squads
    public List<User> Users { get; } = [];
    public List<Student> Students { get; } = [];
    public List<Parent> Parents { get; } = [];
    public List<ActivationInvite> ActivationInvites { get; } = [];
    public List<Project> Projects { get; } = [];
    public List<Squad> Squads { get; } = [];
    public List<SquadMember> SquadMembers { get; } = [];
    public List<Sprint> Sprints { get; } = [];
    public List<SquadTask> SquadTasks { get; } = [];

    // Earlier activity of the other students, so the views do not open empty
    public List<DiscoveryInterview> DiscoveryInterviews { get; } = [];
    public List<StudentTrack> StudentTracks { get; } = [];
    public List<TrackVideoView> TrackVideoViews { get; } = [];
    public List<TrackQuizAttempt> TrackQuizAttempts { get; } = [];
    public List<LessonProgress> LessonProgress { get; } = [];
    public List<StudentBadge> StudentBadges { get; } = [];
    public List<MentorAssignment> MentorAssignments { get; } = [];
    public List<XpTransaction> XpTransactions { get; } = [];
    public List<ActivityEvent> ActivityEvents { get; } = [];

    // Project history, mentor sessions and practice interviews, so every page has something to show (21 Oct 2026)
    public List<SquadWorkLink> SquadWorkLinks { get; } = [];
    public List<ProjectActivity> ProjectActivities { get; } = [];
    public List<LeaveRequest> LeaveRequests { get; } = [];
    public List<PeerReview> PeerReviews { get; } = [];
    public List<SquadReview> SquadReviews { get; } = [];
    public List<MentorSession> MentorSessions { get; } = [];
    public List<JobApplication> JobApplications { get; } = [];

    // The mentor area (26 Oct 2026): earlier sprints, deliverables, per-student reviews, delays and the squads' chats
    public List<ProjectDeliverable> ProjectDeliverables { get; } = [];
    public List<StudentReview> StudentReviews { get; } = [];
    public List<SquadDelay> SquadDelays { get; } = [];
    public List<SquadChatMessage> SquadChatMessages { get; } = [];

    /// <summary>All rows, including the children owned by aggregates (interview answers and recommendations).</summary>
    public IEnumerable<object> All() =>
        new IEnumerable<object>[]
        {
            Schools, Tracks, TrackVideos, TrackQuizQuestions, Modules, Lessons, LessonQuestions, SchoolLessons, Badges,
            LessonLinks, Mentors, JobPostings, RecruitmentQuestions, Users, Students, Parents, ActivationInvites, Projects, Squads, SquadMembers,
            Sprints, SquadTasks, DiscoveryInterviews, DiscoveryInterviews.SelectMany(i => i.Answers),
            DiscoveryInterviews.SelectMany(i => i.Recommendations), StudentTracks, TrackVideoViews, TrackQuizAttempts,
            LessonProgress, LevelExamAttempts, StudentBadges, MentorAssignments, XpTransactions, ActivityEvents,
            SquadWorkLinks, ProjectActivities, LeaveRequests, PeerReviews, SquadReviews, MentorSessions, JobApplications, JobApplications.SelectMany(a => a.Attempts),
            JobApplications.SelectMany(a => a.Attempts).Where(t => t.Certificate is not null).Select(t => t.Certificate!),
            ProjectDeliverables, StudentReviews, SquadDelays, SquadChatMessages,
        }.SelectMany(rows => rows);
}
