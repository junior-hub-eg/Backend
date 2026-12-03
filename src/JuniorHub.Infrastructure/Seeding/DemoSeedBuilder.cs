using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Discovery;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Learning;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Recruitment;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// Builds the demo seed (JH-DCS §9) from the JSON content. Rows that carry business rules are created
/// through the Domain (XP, tracks, interviews, tasks), so the seed obeys the same rules as live data.
/// Content, people and squads get stable ids from <see cref="SeedIds"/>; the earlier-activity rows
/// (interviews, progress, XP) are history and get new ids on every load.
/// </summary>
internal sealed partial class DemoSeedBuilder
{
    public const string EmailDomain = "juniorhub.demo";
    public const string SeedPromptVersion = "seed-data";
    private const int MaxActivityEvents = 15;
    private const int SeededGrade = 9;

    private readonly SeedContent _content;
    private readonly XpOptions _xp;
    private readonly string _passwordHash;
    private readonly DateTime _now;
    private readonly DemoSeed _seed = new();
    private readonly List<Fact> _facts = [];
    private readonly Dictionary<Guid, List<DateTime>> _activeTimes = [];
    private readonly Dictionary<string, Student> _studentsByName = [];
    private readonly List<Student> _activeStudents = [];
    private readonly Dictionary<string, Track> _tracksByCode = [];
    private readonly List<(Lesson Lesson, Badge? Badge)> _lessons = [];
    /// <summary>The course levels that have an exam in learning.json.</summary>
    private readonly HashSet<(Guid ModuleId, TrackLevel Level)> _examLevels = [];

    private DemoSeedBuilder(SeedContent content, XpOptions xp, string passwordHash, DateTime nowUtc)
    {
        _content = content;
        _xp = xp;
        _passwordHash = passwordHash;
        _now = nowUtc;
    }

    public static DemoSeed Build(SeedContent content, XpOptions xp, string passwordHash, DateTime nowUtc)
    {
        var builder = new DemoSeedBuilder(content, xp, passwordHash, nowUtc);
        builder.AddSchoolAndStudents();
        builder.AddPendingStudents();
        builder.AddTracks();
        builder.AddLearning();
        builder.MarkTracksWithCourses();
        builder.AddMentors();
        builder.AddSquads();
        builder.AddProjects();
        builder.AddJobs();
        builder.AddOtherStudentsHistory();
        builder.AddProjectHistory();
        builder.AddMentorAreaHistory();
        builder.AddMentorSessions();
        builder.AddPracticeInterviews();
        builder.AddStreaks();
        builder.AddActivityEvents();
        return builder._seed;
    }

    /// <summary>
    /// Builds only the public catalog data for Production. It deliberately excludes demo accounts,
    /// school records, activity and other user-owned data.
    /// </summary>
    public static DemoSeed BuildCatalog(SeedContent content, XpOptions xp, DateTime nowUtc)
    {
        var builder = new DemoSeedBuilder(content, xp, passwordHash: string.Empty, nowUtc);
        builder.AddTracks();
        builder.AddLearning();
        builder.AddMentors();
        builder.AddJobs();
        return builder._seed;
    }

    public static string EmailFor(string fullName) =>
        $"{fullName.Trim().ToLowerInvariant().Replace(' ', '.')}@{EmailDomain}";

    // M1 ------------------------------------------------------------------------------------------

    private void AddSchoolAndStudents()
    {
        var content = _content.School;
        var school = new School
        {
            Id = SeedIds.For("school", content.School.Key),
            Name = content.School.Name,
            City = content.School.City,
            Country = content.School.Country,
            CreatedUtc = _now.AddDays(-90),
        };
        _seed.Schools.Add(school);
        _seed.SchoolId = school.Id;

        foreach (var s in content.Students)
        {
            var email = EmailFor(s.FullName);
            var id = SeedIds.For("student", email);

            _seed.Users.Add(new User(id, email, _passwordHash, s.FullName, _now.AddDays(-60)));
            var student = new Student(id, school.Id, SeededGrade, s.ClassName, SeedIds.For("student-ref", email));
            GiveAvatar(student, s.Gender);
            _seed.Students.Add(student);
            _studentsByName.Add(s.FullName, student);
            _activeStudents.Add(student);

            _seed.Parents.Add(new Parent
            {
                Id = SeedIds.For("parent", email),
                StudentId = id,
                FullName = s.Parent.FullName,
                Relation = s.Parent.Relation,
            });
        }

        _seed.DemoStudentId = _seed.Users.SingleOrDefault(u => u.Email == User.NormalizeEmail(content.DemoStudentEmail))?.Id
            ?? throw new InvalidOperationException($"The demo student {content.DemoStudentEmail} is not in school.json.");
    }

    /// <summary>
    /// Students the school registered who have not activated yet, each with an activation code and link,
    /// so the activation pages can be shown in the demo.
    /// </summary>
    private void AddPendingStudents()
    {
        var content = _content.School;
        foreach (var s in content.PendingStudents)
        {
            var email = EmailFor(s.FullName);
            var id = SeedIds.For("student", email);

            _seed.Users.Add(User.CreateForSchool(id, email, s.FullName, _now.AddDays(-7)));
            _seed.Students.Add(new Student(id, _seed.SchoolId, SeededGrade, s.ClassName, SeedIds.For("student-ref", email)));
            _seed.Parents.Add(new Parent
            {
                Id = SeedIds.For("parent", email),
                StudentId = id,
                FullName = s.Parent.FullName,
                Relation = s.Parent.Relation,
            });
            _seed.ActivationInvites.Add(new ActivationInvite(id, s.ActivationCode, ActivationLinkToken(email), _now.AddDays(content.ActivationDaysValid))
            {
                Id = SeedIds.For("activation-invite", email),
            });
        }
    }

    /// <summary>The token at the end of the seeded activation link. Stable across resets, so a printed link keeps working.</summary>
    public static string ActivationLinkToken(string email) => SeedIds.For("activation-link", email).ToString("N");

    // M2 ------------------------------------------------------------------------------------------

    private void AddTracks()
    {
        foreach (var (t, index) in _content.Tracks.Tracks.Select((t, i) => (t, i)))
        {
            var track = new Track
            {
                Id = SeedIds.For("track", t.Code),
                Code = t.Code,
                Name = t.Name,
                ShortDescription = t.ShortDescription,
                DiscoveryProfile = t.DiscoveryProfile,
                IconKey = t.IconKey,
                SortOrder = index + 1,
                HasLessons = t.HasLessons,
            };
            _seed.Tracks.Add(track);
            _tracksByCode.Add(t.Code, track);

            _seed.TrackVideos.AddRange(t.Videos.Select((v, i) => new TrackVideo
            {
                Id = SeedIds.For("track-video", $"{t.Code}/{i + 1}"),
                TrackId = track.Id,
                Title = v.Title,
                FileUrl = v.FileUrl,
                PosterUrl = v.PosterUrl,
                DurationSeconds = v.DurationSeconds,
                SortOrder = i + 1,
            }));

            _seed.TrackQuizQuestions.AddRange(t.Quiz.Select((q, i) => new TrackQuizQuestion
            {
                Id = SeedIds.For("track-quiz", $"{t.Code}/{i + 1}"),
                TrackId = track.Id,
                Prompt = q.Prompt,
                Options = q.Options,
                CorrectOptionIndex = q.CorrectOptionIndex,
                Explanation = q.Explanation,
                SortOrder = i + 1,
            }));
        }
    }

    // M3 ------------------------------------------------------------------------------------------

    private void AddLearning()
    {
        foreach (var (m, moduleIndex) in _content.Learning.Modules.Select((m, i) => (m, i)))
        {
            var module = new Module
            {
                Id = SeedIds.For("module", m.Key),
                TrackId = TrackId(m.TrackCode),
                Title = m.Title,
                Summary = m.Summary ?? "",
                IconKey = m.IconKey ?? "",
                SortOrder = moduleIndex + 1,
            };
            _seed.Modules.Add(module);
            foreach (var exam in m.Exams ?? []) _examLevels.Add((module.Id, exam.Level));

            foreach (var (l, lessonIndex) in m.Lessons.Select((l, i) => (l, i)))
            {
                var lesson = new Lesson
                {
                    Id = SeedIds.For("lesson", l.Key),
                    ModuleId = module.Id,
                    Title = l.Title,
                    Concept = l.Concept,
                    Level = l.Level,
                    VideoUrl = l.VideoUrl,
                    DurationSeconds = l.DurationSeconds,
                    TryItStarterCode = l.TryItStarterCode ?? "",
                    TryItExpectedOutput = l.TryItExpectedOutput ?? "",
                    XpReward = _xp.LessonPassed,
                    SortOrder = lessonIndex + 1,
                };
                _seed.Lessons.Add(lesson);

                _seed.LessonQuestions.AddRange(l.Questions.Select((q, i) => new LessonQuestion
                {
                    Id = SeedIds.For("lesson-question", $"{l.Key}/{i + 1}"),
                    LessonId = lesson.Id,
                    Prompt = q.Prompt,
                    Options = q.Options,
                    CorrectOptionIndex = q.CorrectOptionIndex,
                    HelpIfWrong = q.HelpIfWrong,
                    IsSchoolLinked = q.IsSchoolLinked,
                    SortOrder = i + 1,
                }));

                _lessons.Add((lesson, l.Link is null ? null : AddLink(lesson, l.Key, l.Link)));
            }
        }
    }
    /// <summary>A track has lessons once it has a course (decision of 21 Oct 2026).</summary>
    private void MarkTracksWithCourses()
    {
        var withCourses = _seed.Modules.Select(m => m.TrackId).ToHashSet();
        foreach (var track in _seed.Tracks) track.HasLessons = withCourses.Contains(track.Id);
    }


    private Badge AddLink(Lesson lesson, string lessonKey, LessonLinkContent link)
    {
        var schoolLesson = new SchoolLesson
        {
            Id = SeedIds.For("school-lesson", $"{link.Subject}/{link.Grade}/{link.Title}"),
            Subject = link.Subject,
            Grade = link.Grade,
            Unit = link.Unit,
            Title = link.Title,
        };
        var badge = new Badge
        {
            Id = SeedIds.For("badge", link.Badge.Code),
            Code = link.Badge.Code,
            Name = link.Badge.Name,
            Type = BadgeType.SubjectLink,
            IconKey = link.Badge.IconKey,
        };
        _seed.SchoolLessons.Add(schoolLesson);
        _seed.Badges.Add(badge);
        _seed.LessonLinks.Add(new LessonLink
        {
            Id = SeedIds.For("lesson-link", lessonKey),
            LessonId = lesson.Id,
            SchoolLessonId = schoolLesson.Id,
            CardHeadline = link.CardHeadline,
            SchoolExample = link.SchoolExample,
            BridgeText = link.BridgeText,
            GraphSpec = link.GraphSpec?.GetRawText(),
            BadgeId = badge.Id,
        });
        return badge;
    }

    // M4 ------------------------------------------------------------------------------------------

    private void AddMentors()
    {
        _seed.Mentors.AddRange(_content.Mentors.Mentors.Select(m => new Mentor
        {
            Id = SeedIds.For("mentor", m.Key),
            FullName = m.FullName,
            Title = m.Title,
            TrackId = TrackId(m.TrackCode),
            PhotoUrl = m.PhotoUrl,
            YearsOfExperience = m.YearsOfExperience,
            Rating = m.Rating,
            Languages = m.Languages,
            Availability = m.Availability,
            Bio = m.Bio,
            Skills = m.Skills,
            IsActive = true,
        }));
        // Each mentor signs in to monitor their squads (decision of 21 Oct 2026), with the demo password.
        _seed.Users.AddRange(_content.Mentors.Mentors.Select(m =>
            User.CreateMentor(SeedIds.For("mentor", m.Key), MentorEmail(m.Key), _passwordHash, m.FullName, _now.AddDays(-60))));
    }

    /// <summary>"sara-elmasry" signs in as sara.elmasry@mentors.juniorhub.demo.</summary>
    internal static string MentorEmail(string key) => $"{key.Replace('-', '.')}@mentors.juniorhub.demo";


    // M5 ------------------------------------------------------------------------------------------

    private void AddSquads()
    {
        var content = _content.Squads;
        var today = DateOnly.FromDateTime(_now);
        var sprintStart = today.AddDays(-content.SprintStartDaysAgo);
        var sprintStartUtc = sprintStart.ToDateTime(new TimeOnly(8, 0), DateTimeKind.Utc);

        // A random monitor per squad, the same one after every reset.
        var monitorPicker = new Random(2026);
        var monitors = _seed.Mentors.Where(m => m.IsActive).ToList();

        foreach (var s in content.Squads)
        {
            var squad = new Squad
            {
                Id = SeedIds.For("squad", s.Key),
                SchoolId = _seed.SchoolId,
                Name = s.Name,
                ProjectTitle = s.ProjectTitle,
                ProjectDescription = s.ProjectDescription,
                MonitorId = monitors.Count > 0 ? monitors[monitorPicker.Next(monitors.Count)].Id : null,
                ProjectRevealedUtc = sprintStartUtc,
                Level = s.Level ?? TrackLevel.Beginner,
                ProjectStatus = s.Submitted ? ProjectStatus.InReview : ProjectStatus.InProgress,
            };
            _seed.Squads.Add(squad);
            if (s.Key == content.DemoSquadKey) _seed.DemoSquadId = squad.Id;

            _seed.SquadMembers.AddRange(s.Members.Select(m => new SquadMember
            {
                Id = SeedIds.For("squad-member", Student(m.FullName).Id.ToString()),
                SquadId = squad.Id,
                StudentId = Student(m.FullName).Id,
                Role = m.Role,
                JoinedUtc = sprintStartUtc.AddDays(-21),
                SubmittedUtc = s.Submitted ? _now.AddHours(-(s.SubmittedHoursAgo ?? 30) - 5 * s.Members.IndexOf(m)) : null,
            }));

            var sprint = new Sprint
            {
                Id = SeedIds.For("sprint", $"{s.Key}/{content.SprintName}"),
                SquadId = squad.Id,
                Name = content.SprintName,
                StartDate = sprintStart,
                EndDate = sprintStart.AddDays(content.SprintLengthDays - 1),
                Status = SprintStatus.Active,
            };
            _seed.Sprints.Add(sprint);

            var tasks = s.Tasks ?? GenericTasks(content.GenericTasks, s.Members.Select(m => m.FullName).ToList(), s.DoneTasks ?? 0);
            var doneCount = tasks.Count(t => t.Status == SquadTaskStatus.Done);
            var doneSoFar = 0;

            foreach (var (t, index) in tasks.Select((t, i) => (t, i)))
            {
                var assignee = Student(t.Assignee);
                var task = new SquadTask
                {
                    Id = SeedIds.For("squad-task", $"{s.Key}/{index + 1}"),
                    SprintId = sprint.Id,
                    AssigneeStudentId = assignee.Id,
                    Title = t.Title,
                    StoryPoints = t.StoryPoints,
                    SortOrder = index + 1,
                };

                // Finished tasks are spread over the last days of the sprint, oldest first.
                var when = t.Status == SquadTaskStatus.Done
                    ? _now.AddHours(-10 * (doneCount - doneSoFar++) - 2)
                    : sprintStartUtc;
                task.SeedStatus(t.Status, when);
                _seed.SquadTasks.Add(task);

                if (t.Status == SquadTaskStatus.Done)
                {
                    Award(assignee, XpReason.TaskDone, task.Id, _xp.TaskDone, when);
                    Record(assignee, ActivityType.TaskDone, $"Finished the task {task.Title}", task.Id, when);
                }
            }
        }

        AddPastProjects(monitorPicker, monitors);
    }

    /// <summary>
    /// Completed projects of earlier squads, so My Projects has a history: the members left when the monitor approved the
    /// project, every task is Done in one closed sprint. No XP is added, so the demo students' totals stay as planned.
    /// </summary>
    /// <summary>The project catalog (27 Oct 2026), with every squad linked to its project; the demo squad's has its links.</summary>
    private void AddProjects()
    {
        _seed.Projects.AddRange(ProjectSeed.Build(_seed.Squads,
            squad => _seed.SquadMembers.Where(m => m.SquadId == squad.Id).Select(m => m.Role), _now));
        var demo = _seed.Squads.SingleOrDefault(s => s.Id == _seed.DemoSquadId);
        if (demo?.ProjectId is { } projectId)
        {
            var project = _seed.Projects.Single(p => p.Id == projectId);
            ProjectSeed.AddDemoLinks(project);
            ProjectSeed.AddDemoBrief(project);
        }
    }

    private void AddPastProjects(Random monitorPicker, List<Mentor> monitors)
    {
        var content = _content.Squads;
        foreach (var p in content.PastProjects ?? [])
        {
            var members = content.Squads.Single(s => s.Key == p.MembersOf).Members;
            var endUtc = _now.Date.AddDays(-p.EndedDaysAgo).AddHours(14);
            var startUtc = endUtc.AddDays(-p.LengthDays);

            var squad = new Squad
            {
                Id = SeedIds.For("squad", p.Key),
                SchoolId = _seed.SchoolId,
                Name = p.Name,
                ProjectTitle = p.ProjectTitle,
                ProjectDescription = p.ProjectDescription,
                MonitorId = monitors.Count > 0 ? monitors[monitorPicker.Next(monitors.Count)].Id : null,
                ProjectStatus = ProjectStatus.Completed,
                CompletedUtc = endUtc,
                ProjectRevealedUtc = startUtc,
            };
            _seed.Squads.Add(squad);

            _seed.SquadMembers.AddRange(members.Select(m => new SquadMember
            {
                Id = SeedIds.For("squad-member", $"{p.Key}/{Student(m.FullName).Id}"),
                SquadId = squad.Id,
                StudentId = Student(m.FullName).Id,
                Role = m.Role,
                JoinedUtc = startUtc,
                SubmittedUtc = endUtc.AddDays(-1),
                LeftUtc = endUtc,
            }));

            var sprint = new Sprint
            {
                Id = SeedIds.For("sprint", $"{p.Key}/Sprint 1"),
                SquadId = squad.Id,
                Name = "Sprint 1",
                StartDate = DateOnly.FromDateTime(startUtc),
                EndDate = DateOnly.FromDateTime(endUtc),
                Status = SprintStatus.Closed,
            };
            _seed.Sprints.Add(sprint);

            var names = members.Select(m => m.FullName).ToList();
            foreach (var (t, index) in content.GenericTasks.Select((t, i) => (t, i)))
            {
                var task = new SquadTask
                {
                    Id = SeedIds.For("squad-task", $"{p.Key}/{index + 1}"),
                    SprintId = sprint.Id,
                    AssigneeStudentId = Student(names[index % names.Count]).Id,
                    Title = t.Title,
                    StoryPoints = t.StoryPoints,
                    SortOrder = index + 1,
                };
                task.SeedStatus(SquadTaskStatus.Done, startUtc.AddDays(2 + index * 3));
                _seed.SquadTasks.Add(task);
            }
        }
    }

    /// <summary>
    /// Tasks for squads without their own list, shared round-robin between the members:
    /// the first <paramref name="done"/> are Done, then one in progress, one in review, the rest to do.
    /// </summary>
    private static List<SquadTaskContent> GenericTasks(List<GenericTaskContent> generic, List<string> memberNames, int done) =>
        generic.Select((t, i) => new SquadTaskContent(
            t.Title,
            t.StoryPoints,
            memberNames[i % memberNames.Count],
            i < done ? SquadTaskStatus.Done
            : i == done ? SquadTaskStatus.InProgress
            : i == done + 1 ? SquadTaskStatus.Review
            : SquadTaskStatus.ToDo))
        .ToList();

    // M6 ------------------------------------------------------------------------------------------

    private void AddJobs()
    {
        var content = _content.Jobs;
        foreach (var (j, index) in content.Jobs.Select((j, i) => (j, i)))
        {
            var (job, questions) = BuildJob(content, j, index + 1, TrackId(j.TrackCode));
            _seed.JobPostings.Add(job);
            _seed.RecruitmentQuestions.AddRange(questions);
        }
    }

    /// <summary>A practice job and its 5 questions: the common ones, then the job's own.</summary>
    internal static (JobPosting Job, List<RecruitmentQuestion> Questions) BuildJob(JobsFile content, JobContent j, int sortOrder, Guid trackId)
    {
        var job = new JobPosting
        {
            Id = SeedIds.For("job", j.Key),
            CompanyName = j.CompanyName,
            Role = j.Role,
            TrackId = trackId,
            Level = j.Level,
            Skills = j.Skills,
            Description = j.Description,
            SortOrder = sortOrder,
        };
        var questions = content.CommonQuestions.Concat(j.Questions).Select((q, i) => new RecruitmentQuestion
        {
            Id = SeedIds.For("recruitment-question", $"{j.Key}/{i + 1}"),
            JobPostingId = job.Id,
            Prompt = q.Prompt,
            Options = q.Options,
            CorrectOptionIndex = q.CorrectOptionIndex,
            Feedback = q.Feedback,
            SortOrder = i + 1,
        }).ToList();
        return (job, questions);
    }

    // Earlier activity --------------------------------------------------------------------------

    /// <summary>
    /// The active track of each other student, in school.json order. Null means no track yet.
    /// The demo student starts with no track, so the demo can begin with Track Discovery (BR-03).
    /// </summary>
    private static readonly string?[] TrackPattern =
    [
        "FRONTEND", "UIUX", "FRONTEND", "DATA", "AI", "FRONTEND", "MOBILE", "BACKEND", "FRONTEND", "UIUX", "DATA", "GAMING",
        "FRONTEND", "TESTING", "AI", "FRONTEND", "UIUX", "DATA", "MOBILE", "FRONTEND", "BACKEND", null, null,
        // Code Crafters (squad-40), the squad that still needs a Frontend member.
        "BACKEND", "UIUX", "DATA", "TESTING",
    ];

    private void AddOtherStudentsHistory()
    {
        var others = _activeStudents.Where(s => s.Id != _seed.DemoStudentId).ToList();
        foreach (var (student, i) in others.Select((s, i) => (s, i)))
        {
            var code = TrackPattern[i % TrackPattern.Length];
            if (code is null) continue;
            var track = _tracksByCode[code];

            var start = _now.AddDays(-(8 + i % 4)).AddHours(-(i % 6)).AddMinutes(-7 * i);
            var tookInterview = i % 4 != 3;
            // Chosen without an interview: Beginner (decision of 16 Oct 2026).
            var level = tookInterview ? AddInterview(student, track, i, start) : TrackLevel.Beginner;

            var chosen = start.AddMinutes(20);
            _seed.StudentTracks.Add(new StudentTrack(student.Id, track.Id,
                tookInterview ? TrackChoiceSource.Recommended : TrackChoiceSource.ManualChoice, level, chosen));
            student.SetActiveTrack(track.Id);
            Record(student, ActivityType.TrackChosen, $"Chose the {track.Name} track", track.Id, chosen);

            AddVideosAndQuiz(student, track, chosen);
            if (track.HasLessons) AddLessons(student, track, level, i, chosen);
            if (i % 2 == 0) AddMentor(student, track, i, chosen.AddHours(1));
        }
    }

    /// <summary>Adds a completed interview and returns the level it gave for <paramref name="track"/>.</summary>
    private TrackLevel AddInterview(Student student, Track track, int index, DateTime start)
    {
        var interview = new DiscoveryInterview(student.Id, start);
        var answers = InterviewAnswers(track.Code);
        for (var q = 0; q < InterviewQuestions.Length; q++)
        {
            var asked = start.AddMinutes(q + 1);
            interview.AskQuestion(InterviewQuestions[q], QuestionSource.Ai, asked);
            interview.Answer(q + 1, answers[q], AnswerMode.Voice, asked.AddSeconds(40));
        }

        var trackOrder = _seed.Tracks.Select(t => t.Code).ToList();
        var position = trackOrder.IndexOf(track.Code);
        var second = _tracksByCode[trackOrder[(position + 1) % trackOrder.Count]];
        var third = _tracksByCode[trackOrder[(position + 2) % trackOrder.Count]];
        // Most seeded students are beginners; every third one already has some experience.
        var level = index % 3 == 2 ? TrackLevel.Intermediate : TrackLevel.Beginner;
        TrackRecommendation[] top =
        [
            new(track.Id, 84 + index % 7, track.ShortDescription, level, LevelReasons[level]),
            new(second.Id, 70 + index % 5, second.ShortDescription, TrackLevel.Beginner, LevelReasons[TrackLevel.Beginner]),
            new(third.Id, 55 + index % 6, third.ShortDescription, TrackLevel.Beginner, LevelReasons[TrackLevel.Beginner]),
        ];

        var completed = start.AddMinutes(8);
        interview.Complete(top,
            $"You told us you enjoy {Hobbies[track.Code]}. {track.Name} looks like a great fit, with {second.Name} and {third.Name} close behind.",
            ResultSource.Ai, SeedPromptVersion, SeedPromptVersion, completed);
        _seed.DiscoveryInterviews.Add(interview);
        Record(student, ActivityType.DiscoveryCompleted, "Completed Track Discovery", interview.Id, completed);
        return level;
    }

    private static readonly Dictionary<TrackLevel, string> LevelReasons = new()
    {
        [TrackLevel.Beginner] = "You are new to this, so you will start from the first steps.",
        [TrackLevel.Intermediate] = "You have already tried this a little, so you can skip the very first steps.",
        [TrackLevel.Advanced] = "You have built real things in this area already.",
    };

    private void AddVideosAndQuiz(Student student, Track track, DateTime chosen)
    {
        var videos = _seed.TrackVideos.Where(v => v.TrackId == track.Id).ToList();
        foreach (var video in videos)
        {
            var view = new TrackVideoView(student.Id, video.Id);
            view.RecordProgress(100, chosen.AddMinutes(5));
            _seed.TrackVideoViews.Add(view);
            Award(student, XpReason.VideoWatched, video.Id, _xp.VideoWatched, chosen.AddMinutes(5));
        }

        var questions = _seed.TrackQuizQuestions.Where(q => q.TrackId == track.Id).OrderBy(q => q.SortOrder).ToList();
        var passedAt = chosen.AddMinutes(15);
        _seed.TrackQuizAttempts.Add(new TrackQuizAttempt(student.Id, track.Id,
            questions.Select(q => q.CorrectOptionIndex).ToList(), questions.Count, questions.Count, passedAt));
        Award(student, XpReason.TrackQuizPassed, track.Id, _xp.TrackQuizPassed, passedAt);
        Record(student, ActivityType.TrackQuizPassed, $"Passed the {track.Name} track quiz", track.Id, passedAt);
    }

    /// <summary>
    /// Progress in the student's own track. The courses before the current one (the first course with lessons linked
    /// to school, else the first) are finished: every lesson from the student's level on is done and each level's exam
    /// passed. In the current course the first lessons from the student's level are passed and the next one is open;
    /// a level whose lessons are all done also has its exam passed, so the progress never sits in a locked level.
    /// </summary>
    private void AddLessons(Student student, Track track, TrackLevel level, int index, DateTime chosen)
    {
        var courses = _seed.Modules.Where(m => m.TrackId == track.Id).OrderBy(m => m.SortOrder)
            .Select(m => (Module: m, Lessons: _lessons.Where(l => l.Lesson.ModuleId == m.Id)
                .OrderBy(l => l.Lesson.Level).ThenBy(l => l.Lesson.SortOrder).ToList()))
            .Where(c => c.Lessons.Count > 0)
            .ToList();
        if (courses.Count == 0) return;
        var current = Math.Max(0, courses.FindIndex(c => c.Lessons.Any(l => l.Badge is not null)));

        var when = chosen;
        foreach (var (module, lessons) in courses.Take(current))
        {
            foreach (var lesson in lessons.Where(l => l.Lesson.Level >= level)) when = PassLesson(student, lesson, when);
            foreach (var lv in lessons.Select(l => l.Lesson.Level).Where(l => l >= level).Distinct()) PassExam(student, module.Id, lv, when);
        }

        var (currentModule, currentLessons) = courses[current];
        var path = currentLessons.Where(l => l.Lesson.Level >= level).ToList();
        if (path.Count == 0) return;
        var passed = 1 + index % path.Count;
        foreach (var (lesson, j) in path.Select((l, j) => (l, j)))
        {
            if (j > passed || j >= path.Count) break;
            if (j == passed)
            {
                // The lesson after the last passed one is left in progress.
                var hasLink = lesson.Badge is not null;
                var progress = new LessonProgress(student.Id, lesson.Lesson.Id, hasLink, Min(when.AddHours(3), _now.AddHours(-1)));
                if (hasLink) progress.CompleteStep(LessonStep.SchoolLink, hasLink);
                progress.CompleteStep(LessonStep.Video, hasLink);
                _seed.LessonProgress.Add(progress);
                break;
            }
            when = PassLesson(student, lesson, when);
        }
        var done = path.Take(passed).Select(l => l.Lesson.Level).ToList();
        foreach (var lv in done.Distinct().Where(lv => currentLessons.Count(l => l.Lesson.Level == lv) == done.Count(d => d == lv)))
            PassExam(student, currentModule.Id, lv, when);
    }

    private DateTime PassLesson(Student student, (Lesson Lesson, Badge? Badge) item, DateTime after)
    {
        var (lesson, badge) = item;
        // A few hours apart, never later than an hour ago.
        var opened = Min(after.AddHours(3), _now.AddHours(-2));
        var hasLink = badge is not null;
        var progress = new LessonProgress(student.Id, lesson.Id, hasLink, opened);
        if (hasLink) progress.CompleteStep(LessonStep.SchoolLink, hasLink);
        progress.CompleteStep(LessonStep.Video, hasLink);
        progress.CompleteStep(LessonStep.TryIt, hasLink);
        var done = opened.AddMinutes(25);
        progress.RecordQuizAttempt(allCorrect: true, done);
        _seed.LessonProgress.Add(progress);
        Award(student, XpReason.LessonPassed, lesson.Id, lesson.XpReward, done);
        Record(student, ActivityType.LessonPassed, $"Passed the lesson {lesson.Title}", lesson.Id, done);

        if (badge is not null)
        {
            _seed.StudentBadges.Add(new StudentBadge(student.Id, badge.Id, done));
            Record(student, ActivityType.BadgeEarned, $"Earned the badge {badge.Name}", badge.Id, done);
        }
        return done;
    }

    /// <summary>A passed level exam (3 of 3), when the level has one.</summary>
    private void PassExam(Student student, Guid moduleId, TrackLevel level, DateTime when)
    {
        if (!_examLevels.Contains((moduleId, level))) return;
        _seed.LevelExamAttempts.Add(new LevelExamAttempt(student.Id, moduleId, level, 3, 3, Min(when.AddMinutes(30), _now.AddMinutes(-30))));
    }

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;

    private void AddMentor(Student student, Track track, int index, DateTime when)
    {
        var mentors = _seed.Mentors.Where(m => m.TrackId == track.Id).ToList();
        if (mentors.Count == 0) return;
        var mentor = mentors[index / 2 % mentors.Count];
        _seed.MentorAssignments.Add(new MentorAssignment(student.Id, mentor.Id, track.Id, when));
        Record(student, ActivityType.MentorChosen, $"Chose {mentor.FullName} as mentor", mentor.Id, when);
    }

    private void AddStreaks()
    {
        foreach (var student in _seed.Students)
        {
            if (!_activeTimes.TryGetValue(student.Id, out var times)) continue;
            foreach (var day in times.Select(DateOnly.FromDateTime).Distinct().Order())
                student.RecordLearningDay(day);
        }
    }

    /// <summary>The most recent events (JH-DCS §9: 10–15), always including the demo student's, for the parent view.</summary>
    private void AddActivityEvents()
    {
        var demoFacts = _facts.Where(f => f.Student.Id == _seed.DemoStudentId);
        var otherFacts = _facts.Where(f => f.Student.Id != _seed.DemoStudentId)
            .OrderByDescending(f => f.When)
            .Take(MaxActivityEvents - demoFacts.Count());

        _seed.ActivityEvents.AddRange(demoFacts.Concat(otherFacts)
            .OrderBy(f => f.When)
            .Select(f => new ActivityEvent(f.Student.Id, f.Student.SchoolId, f.Type, f.Text, f.RelatedId, f.When)));
    }

    // Project history, mentor sessions and practice interviews (21 Oct 2026) ------------------------

    private static readonly string[] ReviewFeedback =
    [
        "Great teamwork. The app does what the brief asked, the screens are clean and every task was finished on time. Next time, write a short README so new users know how to start.",
        "A solid project. The design and the code fit together well and the demo ran without errors. Keep naming your commits clearly, it made the review easy.",
        "Well done. You split the work fairly and helped each other when someone was stuck. Add a few more tests next time so changes stay safe.",
    ];

    private static readonly string[] PeerComments =
    [
        "Always answered in the chat and helped me when I was stuck.",
        "Finished every task early and explained the code to us.",
        "Good ideas for the design. Could share updates more often.",
        "Kind and patient. Sometimes late with the tasks.",
    ];

    /// <summary>
    /// Phase E (3 Dec 2026): the demo video of the squads that submitted or finished, and their members' anonymous peer
    /// evaluations. Running squads have none yet, so their members can be shown rating.
    /// </summary>
    private void AddDemoAndPeerReviews(Squad squad, List<SquadMember> team, DateTime at, int index)
    {
        var submitted = squad.ProjectStatus is ProjectStatus.Completed or ProjectStatus.InReview;
        if (submitted && team.Count > 0)
        {
            var status = squad.ProjectStatus;
            squad.ProjectStatus = ProjectStatus.InProgress;
            squad.SetDemoVideo($"https://youtu.be/jh-demo-{index + 1:00}", team[0].StudentId, at.AddHours(-3));
            squad.ProjectStatus = status;
        }

        if (!submitted) return;
        foreach (var (reviewer, r) in team.Select((x, i) => (x, i)))
            foreach (var (mate, m) in team.Select((x, i) => (x, i)).Where(x => x.x.StudentId != reviewer.StudentId))
            {
                var review = new PeerReview(squad.Id, reviewer.StudentId, mate.StudentId, at.AddHours(-4))
                {
                    Id = SeedIds.For("peer-review", $"{squad.Id}/{reviewer.StudentId}/{mate.StudentId}"),
                };
                var seed = index + r + m;
                review.Rate(3 + seed % 3, 3 + (seed + 1) % 3, 2 + (seed + 2) % 4,
                    seed % 2 == 0 ? PeerComments[seed % PeerComments.Length] : null, at.AddHours(-4));
                _seed.PeerReviews.Add(review);
            }
    }

    /// <summary>
    /// The monitor's approval and the members' work links for the completed projects, and links from most members of the
    /// running squads. The demo student and the last member of each running squad have none, so Paste Your Links can be shown.
    /// </summary>
    private void AddProjectHistory()
    {
        var members = _seed.SquadMembers.ToLookup(m => m.SquadId);
        foreach (var (squad, index) in _seed.Squads.Select((s, i) => (s, i)))
        {
            var completed = squad.ProjectStatus == ProjectStatus.Completed;
            var team = members[squad.Id].ToList();
            var linkedAt = completed ? squad.CompletedUtc!.Value.AddDays(-2) : _now.AddDays(-1).AddHours(-index);
            foreach (var (member, m) in team.Select((x, i) => (x, i)))
            {
                // A squad waiting for review has every link (26 Oct 2026).
                if (!completed && squad.ProjectStatus != ProjectStatus.InReview
                    && (member.StudentId == _seed.DemoStudentId || m == team.Count - 1)) continue;
                foreach (var kind in SquadWorkLink.For(member.Role))
                {
                    var url = WorkLink(squad, member.Role, kind);
                    _seed.SquadWorkLinks.Add(new SquadWorkLink(squad.Id, member.StudentId, kind, url, linkedAt)
                    {
                        Id = SeedIds.For("work-link", $"{squad.Id}/{member.StudentId}/{kind}"),
                    });
                    AddWorkActivity(squad, member.StudentId, kind, url, linkedAt);
                }
            }

            // One answered leave request in each running squad (phase D), from a member who is not the demo student.
            if (!completed && squad.MonitorId is { } leaveMonitor && team.FirstOrDefault(x => x.StudentId != _seed.DemoStudentId) is { } away)
            {
                var start = DateOnly.FromDateTime(linkedAt).AddDays(-6);
                var leave = new LeaveRequest(squad.Id, away.StudentId, start, start.AddDays(1), "School exams", linkedAt.AddDays(-8))
                {
                    Id = SeedIds.For("leave-request", squad.Id.ToString()),
                };
                leave.Decide(true, leaveMonitor, "Good luck in your exams!", linkedAt.AddDays(-7));
                _seed.LeaveRequests.Add(leave);
            }

            AddDemoAndPeerReviews(squad, team, linkedAt, index);

            if (completed && squad.MonitorId is { } monitorId)
            {
                _seed.SquadReviews.Add(new SquadReview(squad.Id, monitorId, ReviewDecision.Approved,
                    ReviewFeedback[index % ReviewFeedback.Length], squad.CompletedUtc!.Value.AddHours(-2))
                {
                    Id = SeedIds.For("squad-review", squad.Id.ToString()),
                });
            }
        }
    }

    /// <summary>
    /// What the GitHub and Figma webhooks would have reported on the links (2 Dec 2026): two commits on a repository, a
    /// saved version of a design. No XP, so each student's total stays the sum of their XP transactions.
    /// </summary>
    private void AddWorkActivity(Squad squad, Guid studentId, WorkLinkKind kind, string url, DateTime linkedAt)
    {
        string[] titles = kind switch
        {
            WorkLinkKind.GitHub => ["Set up the project structure", "Add the first screens"],
            WorkLinkKind.Figma => ["First wireframes"],
            _ => [],
        };
        foreach (var (title, i) in titles.Select((x, i) => (x, i)))
        {
            var id = SeedIds.For("work-activity", $"{squad.Id}/{studentId}/{kind}/{i}");
            var at = linkedAt.AddHours(2 + i * 5);
            _seed.ProjectActivities.Add(kind == WorkLinkKind.GitHub
                ? new ProjectActivity(squad.Id, studentId, WorkActivitySource.GitHub, WorkActivityKind.Commit, id.ToString("N"), title,
                    $"{url}/commit/{id:N}", null, at, at) { Id = id }
                : new ProjectActivity(squad.Id, studentId, WorkActivitySource.Figma, WorkActivityKind.FigmaVersion, $"version:{id:N}", title,
                    url, null, at, at) { Id = id });
        }
    }

    /// <summary>Example links in the shape each kind expects (GitHub on github.com, designs on figma.com).</summary>
    private static string WorkLink(Squad squad, SquadRole role, WorkLinkKind kind)
    {
        var slug = new string(squad.ProjectTitle.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-').Replace("--", "-");
        var code = SeedIds.For("link-code", $"{squad.Id}/{role}").ToString("N")[..12];
        return kind switch
        {
            WorkLinkKind.GitHub => $"https://github.com/junior-hub-demo/{slug}-{role.ToString().ToLowerInvariant()}",
            WorkLinkKind.LiveSite => $"https://{slug}.vercel.app",
            WorkLinkKind.Api => $"https://{slug}-api.runasp.net/swagger",
            WorkLinkKind.Figma => $"https://www.figma.com/design/{code}/{slug}",
            WorkLinkKind.TestReport => $"https://docs.google.com/spreadsheets/d/{code}",
            _ => $"https://drive.google.com/file/d/{code}/view",
        };
    }

    /// <summary>
    /// Students with a mentor had up to three 1:1 sessions at the mentor's times after choosing them (one each before
    /// 26 Oct 2026), and every second one has a group session booked in the coming days, so My Mentor and the mentor's
    /// dashboard, feedback and sessions show a history.
    /// </summary>
    private void AddMentorSessions()
    {
        var schedules = _content.Mentors.Mentors.ToDictionary(m => SeedIds.For("mentor", m.Key),
            m => (m.Schedule ?? []).SelectMany(d => d.Value.Select(t => (Day: d.Key, Time: TimeOnly.Parse(t)))).ToList());
        var today = DateOnly.FromDateTime(_now);
        var takenAlone = new HashSet<(Guid MentorId, DateTime StartsUtc)>();
        foreach (var (assignment, index) in _seed.MentorAssignments.Select((a, i) => (a, i)))
        {
            if (!schedules.TryGetValue(assignment.MentorId, out var times) || times.Count == 0) continue;
            var slots = Enumerable.Range(-14, 29).Select(today.AddDays)
                .SelectMany(day => times.Where(t => t.Day == day.DayOfWeek).Select(t => SchoolCalendar.ToUtc(day, t.Time)))
                .Order().ToList();

            var past = slots.Where(s => s > assignment.StartedUtc && s.AddMinutes(MentorSession.DurationMinutes) < _now).ToList();
            for (var n = 0; n < Math.Min(3, past.Count); n++)
            {
                // The first one keeps its id from before, so a database loaded earlier is not given a second copy.
                var start = past[(index + n * 2) % past.Count];
                if (!takenAlone.Add((assignment.MentorId, start))) continue;
                _seed.MentorSessions.Add(new MentorSession(assignment.MentorId, assignment.StudentId, MentorSessionType.OneToOne, start,
                    Min(assignment.StartedUtc.AddMinutes(30), start.AddDays(-1)))
                {
                    Id = SeedIds.For("mentor-session", n == 0 ? $"{assignment.StudentId}/past" : $"{assignment.StudentId}/past-{n + 1}"),
                });
            }

            // In the second week, so the nearest times stay free to book in the demo.
            var upcoming = slots.Where(s => s > _now.AddDays(7)).ToList();
            if (index % 2 == 0 && upcoming.Count > 0)
            {
                _seed.MentorSessions.Add(new MentorSession(assignment.MentorId, assignment.StudentId, MentorSessionType.Group,
                    upcoming[index % Math.Min(upcoming.Count, 3)], _now.AddHours(-3 - index))
                {
                    Id = SeedIds.For("mentor-session", $"{assignment.StudentId}/upcoming"),
                });
            }
        }
    }

    /// <summary>
    /// Practice interviews for the job of the student's track: one in three passed on the second try, one in three on the
    /// first, so Recruitment Practice and Certification have results. XP and activity are given as the live flow does.
    /// </summary>
    private void AddPracticeInterviews()
    {
        var jobs = _seed.JobPostings.ToDictionary(j => j.TrackId);
        var questions = _seed.RecruitmentQuestions.ToLookup(q => q.JobPostingId);
        var students = _seed.Students.ToDictionary(s => s.Id);
        foreach (var (track, index) in _seed.StudentTracks.Where(t => t.Status == StudentTrackStatus.Active).Select((t, i) => (t, i)))
        {
            if (index % 3 == 2 || !jobs.TryGetValue(track.TrackId, out var job)) continue;
            var student = students[track.StudentId];
            var asked = questions[job.Id].OrderBy(q => q.SortOrder).ToList();
            var applied = Min(track.SelectedUtc.AddDays(1), _now.AddHours(-6));

            var application = new JobApplication(student.Id, job.Id, applied) { Id = SeedIds.For("job-application", $"{student.Id}/{job.Id}") };
            if (index % 3 == 0) application.RecordAttempt(Answers(asked, wrong: 3), asked.Count - 3, applied.AddMinutes(10));
            var attempt = application.RecordAttempt(Answers(asked, wrong: 1), asked.Count - 1, applied.AddMinutes(25));
            var code = "JH-SIM-" + new string(SeedIds.For("certificate", application.Id.ToString()).ToString("N").ToUpperInvariant()
                .Where(char.IsLetterOrDigit).Take(6).ToArray());
            attempt.IssueCertificate(code, attempt.CompletedUtc);
            _seed.JobApplications.Add(application);

            Award(student, XpReason.SimulationCompleted, job.Id, _xp.SimulationCompleted, attempt.CompletedUtc);
            Record(student, ActivityType.SimulationCompleted, $"Passed the practice interview for {job.Role}", job.Id, attempt.CompletedUtc);
        }
    }

    /// <summary>The right answers with the first <paramref name="wrong"/> of them changed to another option.</summary>
    private static List<int> Answers(List<RecruitmentQuestion> questions, int wrong) =>
        questions.Select((q, i) => i < wrong ? (q.CorrectOptionIndex + 1) % q.Options.Count : q.CorrectOptionIndex).ToList();

    // Helpers -------------------------------------------------------------------------------------

    private void Award(Student student, XpReason reason, Guid sourceId, int points, DateTime when)
    {
        var transaction = student.AwardXp(reason, sourceId, points, when);
        _seed.XpTransactions.Add(transaction);
        Touch(student, when);
    }

    private void Record(Student student, ActivityType type, string text, Guid relatedId, DateTime when)
    {
        _facts.Add(new Fact(student, type, text, relatedId, when));
        Touch(student, when);
    }

    private void Touch(Student student, DateTime when)
    {
        if (!_activeTimes.TryGetValue(student.Id, out var times)) _activeTimes[student.Id] = times = [];
        times.Add(when);
    }

    private readonly Dictionary<Gender, int> _avatarTurn = new() { [Gender.Male] = 0, [Gender.Female] = 0 };

    /// <summary>
    /// A demo student's gender and a smiling avatar of that gender, the characters given in turn so a squad
    /// looks varied (21 Oct 2026). Without a gender the student is asked, as a real one would be.
    /// </summary>
    private void GiveAvatar(Student student, Gender? gender)
    {
        if (gender is not { } g) return;
        student.SetGender(g);
        var turn = _avatarTurn[g]++;
        student.PhotoUrl = ChangeAvatarHandler.PathOf($"{(g == Gender.Male ? "boy" : "girl")}-{turn % 4 + 1}-smile");
    }

    private Student Student(string fullName) =>
        _studentsByName.TryGetValue(fullName, out var student)
            ? student
            : throw new InvalidOperationException($"Student '{fullName}' is used in the seed but not listed in school.json.");

    private Guid TrackId(string code) =>
        _tracksByCode.TryGetValue(code, out var track)
            ? track.Id
            : throw new InvalidOperationException($"Track '{code}' is used in the seed but not listed in tracks.json.");

    private sealed record Fact(Student Student, ActivityType Type, string Text, Guid RelatedId, DateTime When);

    // Interview content for the other students' earlier interviews -------------------------------

    private static readonly string[] InterviewQuestions =
    [
        "When you have free time, what do you most enjoy doing?",
        "Which school subjects do you enjoy the most?",
        "Do you prefer making things look good, or making things work?",
        "When something you are making does not work, what do you do?",
        "Do you like working alone or with a team?",
    ];

    private static readonly Dictionary<string, string> Hobbies = new()
    {
        ["MOBILE"] = "trying new apps on your phone",
        ["FRONTEND"] = "building things you can see on a screen",
        ["BACKEND"] = "solving logic puzzles",
        ["UIUX"] = "drawing and designing",
        ["AI"] = "asking how smart machines work",
        ["TESTING"] = "finding mistakes others miss",
        ["DATA"] = "finding patterns in numbers",
        ["GAMING"] = "playing and imagining games",
    };

    private static readonly Dictionary<string, string> Subjects = new()
    {
        ["MOBILE"] = "Science and Art.",
        ["FRONTEND"] = "Math and Art.",
        ["BACKEND"] = "Math, especially algebra.",
        ["UIUX"] = "Art and English.",
        ["AI"] = "Math and Physics.",
        ["TESTING"] = "Science, I like experiments.",
        ["DATA"] = "Math, especially statistics.",
        ["GAMING"] = "Physics and Art.",
    };

    private static readonly Dictionary<string, string> Styles = new()
    {
        ["MOBILE"] = "Both, but I want it to feel good in my hand.",
        ["FRONTEND"] = "Both. I like when it looks nice and also works.",
        ["BACKEND"] = "Making things work.",
        ["UIUX"] = "Making things look good and easy to use.",
        ["AI"] = "Making things work, and making them smarter.",
        ["TESTING"] = "Making sure things work properly.",
        ["DATA"] = "Making things work and understanding why.",
        ["GAMING"] = "Making things fun.",
    };

    private static string[] InterviewAnswers(string trackCode) =>
    [
        $"I really like {Hobbies[trackCode]}.",
        Subjects[trackCode],
        Styles[trackCode],
        "I try a few different ideas until it works, and sometimes I ask a friend.",
        "With a team. It is more fun to build things with friends.",
    ];
}
