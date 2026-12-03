namespace JuniorHub.Domain.Enums;

/// <summary>
/// What triggered the notification: one stable code per event type so the frontend can show the right icon
/// and the locale file can render the right message.
/// </summary>
public enum NotificationType
{
    // Session events
    SessionBooked,
    SessionCancelled,
    SessionReminder,

    // Mentor/monitor events
    ProjectSubmitted,
    ProjectReviewDue,

    // Student events
    MentorAssigned,
    AssignmentGraded,
    QuestionAnswered,

    // Admin / platform
    SignupPendingApproval,
    SignupApproved,
    SignupRejected,
    SystemMessage,

    // Requests the admin decides on (review notes of 25 Oct 2026)
    MentorChangeRequested,
    MentorChangeApproved,
    MentorChangeRejected,
    MentorTrackRequested,
    MentorTrackApproved,
    MentorTrackRejected,
    StudentAssigned,
    AnnouncementPublished,

    // The mentor area (design of 26 Oct 2026)
    ProjectReviewed,
    SquadMarkedLate,
    SprintDateChangeRequested,
    SprintDateChangeApproved,
    SprintDateChangeRejected,
    MentorReportSent,
    MentorReportAnswered,
    SquadChatMessage,

    // A mentor-student private message (26 Oct 2026)
    DirectMessage,

    // School teachers (teacher design, 26 Oct 2026)
    TeacherReminder,
    TeacherHint,
    TeacherMessage,
    ClassBroadcast,
    ClassEventScheduled,
    CertificateIssued,
    /// <summary>To the admins: certificates found for finished levels, tracks or projects wait for their signature.</summary>
    CertificatesPending,
    /// <summary>A student asks to change track (26 Oct 2026); the admin decides.</summary>
    TrackChangeRequested,
    TrackChangeApproved,
    TrackChangeRejected,
    AssignmentPublished,
    SubmissionReceived,
    StudentQuestionAsked,

    // The internship watch (phase D, 1 Dec 2026)
    TaskDueTomorrow,
    TaskDueToday,
    TaskBlocked,
    TaskUnblocked,
    InactiveNudge,
    MemberInactive,
    SquadAtRisk,
    LeaveRequested,
    LeaveApproved,
    LeaveRejected,
}
