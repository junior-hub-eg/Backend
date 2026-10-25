using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Teaching;

/// <summary>A message in a class's channel: the teacher's broadcasts and the students' replies (teacher design, 26 Oct 2026).</summary>
public sealed class ClassChannelMessage : Entity
{
    public Guid ClassId { get; set; }
    public Guid SenderId { get; set; }
    /// <summary>"Teacher" or "Student".</summary>
    public string SenderRole { get; set; } = "";
    public string Text { get; set; } = "";
    /// <summary>A broadcast also reaches the students as a notification.</summary>
    public bool IsBroadcast { get; set; }
    public DateTime CreatedUtc { get; set; }
}

/// <summary>Kinds of a teacher's calendar events; the calendar's channels group by them.</summary>
public static class TeacherEventKinds
{
    public const string Lesson = "Lesson";
    public const string OfficeHour = "OfficeHour";
    public const string OneOnOne = "OneOnOne";
    public const string Review = "Review";
    public const string Meeting = "Meeting";

    public static readonly IReadOnlyList<string> All = [Lesson, OfficeHour, OneOnOne, Review, Meeting];
}

/// <summary>
/// Something on the teacher's timetable: a lesson, office hours, a 1-on-1 with a student, a review or a staff meeting.
/// Assignment due dates and the weekly plan are shown next to them but are not stored here.
/// </summary>
public sealed class TeacherEvent : Entity
{
    public Guid TeacherId { get; set; }
    public string Kind { get; set; } = TeacherEventKinds.Lesson;
    public string Title { get; set; } = "";
    public string? Notes { get; set; }
    /// <summary>A room or a meeting link.</summary>
    public string? Location { get; set; }
    /// <summary>The class it is for; null for the teacher only or one student.</summary>
    public Guid? ClassId { get; set; }
    /// <summary>The student of a 1-on-1.</summary>
    public Guid? StudentId { get; set; }
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public DateTime CreatedUtc { get; set; }
}

/// <summary>The teacher's own settings: the booking link, the office and which notifications they want.</summary>
public sealed class TeacherSettings : Entity
{
    /// <summary>Shares its Id with the teacher.</summary>
    public string BookingSlug { get; set; } = "";
    public string? OfficeLocation { get; set; }
    public bool NotifyMessages { get; set; } = true;
    public bool NotifySubmissions { get; set; } = true;
    public bool NotifyQuestions { get; set; } = true;
    public bool WeeklyDigest { get; set; } = true;
    public DateTime UpdatedUtc { get; set; }
}

/// <summary>What a teacher sent a student from the dashboard or the progress page: a reminder, a hint, a note to the parent or a certificate.</summary>
public sealed class StudentNudge : Entity
{
    public Guid TeacherId { get; set; }
    public Guid StudentId { get; set; }
    /// <summary>Reminder, Hint, Parent or Certificate.</summary>
    public string Kind { get; set; } = "Reminder";
    public Guid? AssignmentId { get; set; }
    public string Text { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
}
