# Database ERD

Generated from `src/JuniorHub.Infrastructure/Persistence/Migrations/JuniorHubDbContextModelSnapshot.cs` (EF Core 9).

- Database: SQL Server, schema `jh`, 37 tables
- All primary keys are `uniqueidentifier`
- Every foreign key is `ON DELETE RESTRICT` (no cascades)
- `json` columns hold a list of strings stored as JSON (EF primitive collections)
- Quoted text after a string column is its max length; columns without one are `nvarchar(max)`

Update this file when a migration changes the model.

## Overview

All tables and relationships, no columns. Most tables hang off `Students` and `Tracks`.

```mermaid
erDiagram
  Users ||--o| Students : "is"
  Users ||--o{ OneTimeCodes : ""
  Users ||--o{ RefreshTokens : ""
  Schools |o--o{ Students : ""
  Students ||--o{ Parents : ""
  Students ||--o{ ActivationInvites : ""
  Tracks |o--o{ Students : "active"
  Students ||--o{ StudentTracks : ""
  Tracks ||--o{ StudentTracks : ""
  Tracks ||--o{ TrackVideos : ""
  TrackVideos ||--o{ TrackVideoViews : ""
  Students ||--o{ TrackVideoViews : ""
  Tracks ||--o{ TrackQuizQuestions : ""
  Tracks ||--o{ TrackQuizAttempts : ""
  Students ||--o{ TrackQuizAttempts : ""
  Students ||--o{ DiscoveryInterviews : ""
  Tracks |o--o{ DiscoveryInterviews : "chosen"
  DiscoveryInterviews ||--o{ DiscoveryAnswers : ""
  DiscoveryInterviews ||--o{ DiscoveryRecommendations : ""
  Tracks ||--o{ DiscoveryRecommendations : ""
  Tracks ||--o{ Modules : ""
  Modules ||--o{ Lessons : ""
  Lessons ||--o{ LessonQuestions : ""
  Lessons ||--o{ LessonLinks : ""
  SchoolLessons ||--o{ LessonLinks : ""
  Badges ||--o{ LessonLinks : ""
  Badges ||--o{ StudentBadges : ""
  Students ||--o{ StudentBadges : ""
  Students ||--o{ LessonProgress : ""
  Lessons ||--o{ LessonProgress : ""
  Students ||--o{ XpTransactions : ""
  Schools ||--o{ Squads : ""
  Squads ||--o| Sprints : ""
  Squads ||--o{ SquadMembers : ""
  Students ||--o| SquadMembers : ""
  Sprints ||--o{ SquadTasks : ""
  Students |o--o{ SquadTasks : "assignee"
  Squads ||--o{ SquadWorkLinks : ""
  Students ||--o{ SquadWorkLinks : ""
  Tracks ||--o{ Mentors : ""
  Mentors ||--o{ MentorAssignments : ""
  Students ||--o| MentorAssignments : ""
  Tracks ||--o{ JobPostings : ""
  JobPostings ||--o{ RecruitmentQuestions : ""
  JobPostings ||--o{ JobApplications : ""
  Students ||--o{ JobApplications : ""
  JobApplications ||--o{ SimulationAttempts : ""
  SimulationAttempts ||--o| SimulationCertificates : ""
  Students ||--o{ ActivityEvents : ""
  Schools |o--o{ ActivityEvents : ""
```

## People and auth

`Students.Id` is the same value as `Users.Id` (one-to-one). `OneTimeCodes` and `RefreshTokens` store hashes only.

```mermaid
erDiagram
  Users ||--o| Students : "Student.Id = User.Id"
  Schools |o--o{ Students : "enrolls"
  Tracks |o--o{ Students : "active track"
  Students ||--o{ Parents : "has"
  Students ||--o{ ActivationInvites : "invited via"
  Users ||--o{ OneTimeCodes : "OTP"
  Users ||--o{ RefreshTokens : "sessions"
  Users {
    uuid Id PK
    string Email UK "256"
    string FullName "150"
    string Phone "20"
    string PasswordHash
    string Role "30"
    string Status "30"
    int FailedLoginCount
    datetime LockoutEndUtc "nullable"
    datetime LastLoginUtc "nullable"
    datetime CreatedUtc
  }
  Students {
    uuid Id PK, FK "= Users.Id"
    uuid StudentRef UK
    uuid SchoolId FK "nullable"
    uuid ActiveTrackId FK "nullable"
    int Grade "nullable"
    string ClassName "10"
    string PhotoUrl "500"
    int TotalXp
    int StreakDays
    date LastActiveDate "nullable"
  }
  Schools {
    uuid Id PK
    string Name "150"
    string City "80"
    string Country "30"
    datetime CreatedUtc
  }
  Parents {
    uuid Id PK
    uuid StudentId FK
    string FullName "150"
    string Relation "30"
  }
  ActivationInvites {
    uuid Id PK
    uuid StudentId FK
    string Code UK "6"
    string LinkToken UK "100"
    datetime ExpiresUtc
    datetime UsedUtc "nullable"
  }
  OneTimeCodes {
    uuid Id PK
    uuid UserId FK
    string Kind "30"
    string SecretHash "64"
    int FailedAttempts
    datetime CreatedUtc
    datetime ExpiresUtc
    datetime ConsumedUtc "nullable"
  }
  RefreshTokens {
    uuid Id PK
    uuid UserId FK
    string TokenHash UK "64"
    datetime CreatedUtc
    datetime ExpiresUtc
    datetime RevokedUtc "nullable"
  }
  Tracks {
    uuid Id PK
  }
```

## Tracks and discovery

Unique: `StudentTracks(StudentId, TrackId)`, `TrackVideoViews(StudentId, TrackVideoId)`, `DiscoveryAnswers(InterviewId, OrderIndex)`, `DiscoveryRecommendations(InterviewId, Rank)`.

```mermaid
erDiagram
  Students ||--o{ StudentTracks : "selects"
  Tracks ||--o{ StudentTracks : ""
  Tracks ||--o{ TrackVideos : "intro videos"
  TrackVideos ||--o{ TrackVideoViews : ""
  Students ||--o{ TrackVideoViews : "watches"
  Tracks ||--o{ TrackQuizQuestions : ""
  Tracks ||--o{ TrackQuizAttempts : ""
  Students ||--o{ TrackQuizAttempts : "takes"
  Students ||--o{ DiscoveryInterviews : "AI interview"
  Tracks |o--o{ DiscoveryInterviews : "chosen track"
  DiscoveryInterviews ||--o{ DiscoveryAnswers : ""
  DiscoveryInterviews ||--o{ DiscoveryRecommendations : "top 3"
  Tracks ||--o{ DiscoveryRecommendations : ""
  Tracks {
    uuid Id PK
    string Code UK "20"
    string Name "60"
    string ShortDescription "200"
    string DiscoveryProfile "2000"
    string IconKey "40"
    bool HasLessons
    int SortOrder
  }
  StudentTracks {
    uuid Id PK
    uuid StudentId FK
    uuid TrackId FK
    string Level "30"
    string Source "30"
    string Status "30"
    datetime SelectedUtc
    datetime EndedUtc "nullable"
  }
  TrackVideos {
    uuid Id PK
    uuid TrackId FK
    string Title "120"
    string FileUrl "500"
    string PosterUrl "500"
    int DurationSeconds
    int SortOrder
  }
  TrackVideoViews {
    uuid Id PK
    uuid StudentId FK
    uuid TrackVideoId FK
    int WatchedPercent
    datetime CompletedUtc "nullable"
  }
  TrackQuizQuestions {
    uuid Id PK
    uuid TrackId FK
    string Prompt "500"
    json Options
    int CorrectOptionIndex
    string Explanation "300"
    int SortOrder
  }
  TrackQuizAttempts {
    uuid Id PK
    uuid StudentId FK
    uuid TrackId FK
    json Answers
    int Score
    int Total
    bool Passed
    datetime SubmittedUtc
  }
  DiscoveryInterviews {
    uuid Id PK
    uuid StudentId FK
    uuid ChosenTrackId FK "nullable"
    string Mode "30"
    string Path "30"
    string Status "30"
    int MaxQuestions
    string AiSummary "1500"
    string ResultSource "30"
    string ModelId "80"
    string PromptVersion "60"
    datetime StartedUtc
    datetime CompletedUtc "nullable"
  }
  DiscoveryAnswers {
    uuid Id PK
    uuid InterviewId FK
    int OrderIndex
    string QuestionSource "30"
    string QuestionText "500"
    string AnswerMode "30"
    string Transcript "4000"
    datetime AskedUtc
    datetime AnsweredUtc "nullable"
  }
  DiscoveryRecommendations {
    uuid Id PK
    uuid InterviewId FK
    uuid TrackId FK
    int Rank
    int MatchPercent
    string Reason "300"
    string Level "30"
    string LevelReason "300"
  }
  Students {
    uuid Id PK
  }
```

## Learning: lessons, XP, badges

Unique: `LessonProgress(StudentId, LessonId)`, `StudentBadges(StudentId, BadgeId)`, `LessonLinks(LessonId, SchoolLessonId)`, `XpTransactions(StudentId, Reason, SourceId)` so the same source never awards XP twice. `XpTransactions.SourceId` is not a foreign key.

```mermaid
erDiagram
  Tracks ||--o{ Modules : ""
  Modules ||--o{ Lessons : ""
  Lessons ||--o{ LessonQuestions : "quiz"
  Lessons ||--o{ LessonLinks : "school link"
  SchoolLessons ||--o{ LessonLinks : ""
  Badges ||--o{ LessonLinks : "awards"
  Students ||--o{ LessonProgress : ""
  Lessons ||--o{ LessonProgress : ""
  Students ||--o{ StudentBadges : "earns"
  Badges ||--o{ StudentBadges : ""
  Students ||--o{ XpTransactions : "ledger"
  Modules {
    uuid Id PK
    uuid TrackId FK
    string Title "120"
    int SortOrder
  }
  Lessons {
    uuid Id PK
    uuid ModuleId FK
    string Title "120"
    string Concept "60"
    string Level "30"
    string VideoUrl "500"
    int DurationSeconds
    string TryItStarterCode "4000"
    string TryItExpectedOutput "500"
    int XpReward
    int SortOrder
  }
  LessonQuestions {
    uuid Id PK
    uuid LessonId FK
    string Prompt "500"
    json Options
    int CorrectOptionIndex
    string HelpIfWrong "400"
    bool IsSchoolLinked
    int SortOrder
  }
  SchoolLessons {
    uuid Id PK
    string Subject "30"
    int Grade
    string Unit "80"
    string Title "120"
  }
  LessonLinks {
    uuid Id PK
    uuid LessonId FK
    uuid SchoolLessonId FK
    uuid BadgeId FK
    string CardHeadline "80"
    string BridgeText "300"
    string SchoolExample "200"
    string GraphSpec
  }
  Badges {
    uuid Id PK
    string Code UK "40"
    string Name "80"
    string Type "30"
    string IconKey "40"
  }
  StudentBadges {
    uuid Id PK
    uuid StudentId FK
    uuid BadgeId FK
    datetime EarnedUtc
  }
  LessonProgress {
    uuid Id PK
    uuid StudentId FK
    uuid LessonId FK
    string CurrentStep "30"
    bool VideoDone
    bool TryItDone
    bool SchoolLinkDone
    int QuizAttempts
    datetime StartedUtc
    datetime CompletedUtc "nullable"
  }
  XpTransactions {
    uuid Id PK
    uuid StudentId FK
    int Points
    string Reason "30"
    uuid SourceId "polymorphic"
    datetime CreatedUtc
  }
  Tracks {
    uuid Id PK
  }
  Students {
    uuid Id PK
  }
```

## Interns: squads and sprints

A student is in at most one squad (`SquadMembers.StudentId` unique) and a squad has at most one sprint (`Sprints.SquadId` unique). Unique: `SquadWorkLinks(SquadId, StudentId, Kind)`.

```mermaid
erDiagram
  Schools ||--o{ Squads : ""
  Squads ||--o{ SquadMembers : "members"
  Students ||--o| SquadMembers : "one squad"
  Squads ||--o| Sprints : "one sprint"
  Sprints ||--o{ SquadTasks : "tasks"
  Students |o--o{ SquadTasks : "assignee"
  Squads ||--o{ SquadWorkLinks : ""
  Students ||--o{ SquadWorkLinks : ""
  Squads {
    uuid Id PK
    uuid SchoolId FK
    string Name "60"
    string ProjectTitle "120"
    string ProjectDescription "1000"
  }
  SquadMembers {
    uuid Id PK
    uuid SquadId FK
    uuid StudentId FK, UK
    string Role "30"
    datetime JoinedUtc
  }
  Sprints {
    uuid Id PK
    uuid SquadId FK, UK
    string Name "60"
    date StartDate
    date EndDate
    string Status "30"
  }
  SquadTasks {
    uuid Id PK
    uuid SprintId FK
    uuid AssigneeStudentId FK "nullable"
    string Title "150"
    string Description "1000"
    string Status "30"
    int StoryPoints
    int SortOrder
    datetime UpdatedUtc
    datetime CompletedUtc "nullable"
  }
  SquadWorkLinks {
    uuid Id PK
    uuid SquadId FK
    uuid StudentId FK
    string Kind "30"
    string Url "500"
    datetime UpdatedUtc
  }
  Schools {
    uuid Id PK
  }
  Students {
    uuid Id PK
  }
```

## Recruitment, mentorship and activity

Unique: `JobApplications(StudentId, JobPostingId)`, `SimulationAttempts(JobApplicationId, AttemptNo)`. A student has at most one mentor (`MentorAssignments.StudentId` unique) and an attempt has at most one certificate. `ActivityEvents.RelatedId` is not a foreign key.

```mermaid
erDiagram
  Tracks ||--o{ JobPostings : ""
  JobPostings ||--o{ RecruitmentQuestions : ""
  JobPostings ||--o{ JobApplications : ""
  Students ||--o{ JobApplications : "applies"
  JobApplications ||--o{ SimulationAttempts : ""
  SimulationAttempts ||--o| SimulationCertificates : ""
  Tracks ||--o{ Mentors : ""
  Mentors ||--o{ MentorAssignments : ""
  Students ||--o| MentorAssignments : "one mentor"
  Students ||--o{ ActivityEvents : "feed"
  Schools |o--o{ ActivityEvents : ""
  JobPostings {
    uuid Id PK
    uuid TrackId FK
    string CompanyName "100"
    string Role "100"
    string Level "30"
    string Skills "300"
    string Description "1500"
    bool IsSimulation
    int SortOrder
  }
  RecruitmentQuestions {
    uuid Id PK
    uuid JobPostingId FK
    string Prompt "600"
    json Options
    int CorrectOptionIndex
    string Feedback "300"
    int SortOrder
  }
  JobApplications {
    uuid Id PK
    uuid StudentId FK
    uuid JobPostingId FK
    string Status "30"
    datetime AppliedUtc
  }
  SimulationAttempts {
    uuid Id PK
    uuid JobApplicationId FK
    int AttemptNo
    json Answers
    int ScorePercent
    bool Passed
    datetime CompletedUtc
  }
  SimulationCertificates {
    uuid Id PK
    uuid SimulationAttemptId FK, UK
    string CertificateCode UK "20"
    datetime IssuedUtc
  }
  Mentors {
    uuid Id PK
    uuid TrackId FK
    string FullName "150"
    string Title "120"
    string Bio "1000"
    string Skills "300"
    string Languages "100"
    string Availability "100"
    int YearsOfExperience
    decimal Rating
    string PhotoUrl "500"
    bool IsActive
  }
  MentorAssignments {
    uuid Id PK
    uuid StudentId FK, UK
    uuid MentorId FK
    datetime StartedUtc
    datetime EndedUtc "nullable"
  }
  ActivityEvents {
    uuid Id PK
    uuid StudentId FK
    uuid SchoolId FK "nullable"
    string Type "30"
    string Text "200"
    uuid RelatedId "polymorphic"
    datetime CreatedUtc
  }
  Tracks {
    uuid Id PK
  }
  Students {
    uuid Id PK
  }
  Schools {
    uuid Id PK
  }
```
