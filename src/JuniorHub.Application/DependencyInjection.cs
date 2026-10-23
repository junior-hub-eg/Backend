using FluentValidation;
using JuniorHub.Application.Assistant;
using JuniorHub.Application.Auth;
using JuniorHub.Application.Auth.Activation;
using JuniorHub.Application.Auth.PasswordReset;
using JuniorHub.Application.Auth.Registration;
using JuniorHub.Application.Discovery;
using JuniorHub.Application.Hub;
using JuniorHub.Application.Interns;
using JuniorHub.Application.Learning;
using JuniorHub.Application.Mentorship;
using JuniorHub.Application.Recruitment;
using JuniorHub.Application.Students;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use cases and validators.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        services.AddScoped<LoginHandler>();
        services.AddScoped<Admin.GetAdminOverviewHandler>();
        services.AddScoped<Admin.GetAdminStudentsHandler>();
        services.AddScoped<Admin.GetAdminStudentHandler>();
        services.AddScoped<Admin.ChangeStudentMentorHandler>();
        services.AddScoped<Admin.GetAdminSquadsHandler>();
        services.AddScoped<Admin.SetSquadMonitorHandler>();
        services.AddScoped<Admin.GetAdminMentorsHandler>();
        services.AddScoped<Admin.GetAdminMentorHandler>();
        services.AddScoped<Admin.CreateMentorHandler>();
        services.AddScoped<Admin.UpdateMentorHandler>();
        services.AddScoped<Admin.GetAdminTracksHandler>();
        services.AddScoped<Admin.GetAdminsHandler>();
        services.AddScoped<Admin.CreateAdminHandler>();
        services.AddScoped<RefreshHandler>();
        services.AddScoped<LogoutHandler>();
        services.AddScoped<CheckActivationHandler>();
        services.AddScoped<CompleteActivationHandler>();
        services.AddScoped<RegisterHandler>();
        services.AddScoped<ConfirmEmailHandler>();
        services.AddScoped<ResendCodeHandler>();
        services.AddScoped<ForgotPasswordHandler>();
        services.AddScoped<VerifyResetCodeHandler>();
        services.AddScoped<ResetPasswordHandler>();
        services.AddScoped<GetMeHandler>();
        services.AddScoped<ChangeAvatarHandler>();
        services.AddScoped<SetGenderHandler>();
        services.AddScoped<ChangePasswordHandler>();
        services.AddScoped<GetHubHandler>();
        services.AddScoped<StartInterviewHandler>();
        services.AddScoped<SubmitAnswerHandler>();
        services.AddScoped<FinishInterviewHandler>();
        services.AddScoped<AbandonInterviewHandler>();
        services.AddScoped<GetCurrentDiscoveryHandler>();
        services.AddScoped<GetSquadHandler>();
        services.AddScoped<GetMyProjectsHandler>();
        services.AddScoped<GetMyProjectHandler>();
        services.AddScoped<GetInternshipAccessHandler>();
        services.AddScoped<JoinSquadHandler>();
        services.AddScoped<CreateTaskHandler>();
        services.AddScoped<GetProjectStatusHandler>();
        services.AddScoped<SubmitWorkHandler>();
        services.AddScoped<WithdrawSubmissionHandler>();
        services.AddScoped<GetMonitoredSquadsHandler>();
        services.AddScoped<GetMonitoredSquadHandler>();
        services.AddScoped<ReviewProjectHandler>();
        services.AddScoped<GetWorkLinksHandler>();
        services.AddScoped<SaveWorkLinksHandler>();
        services.AddScoped<GetSprintHandler>();
        services.AddScoped<GetTasksHandler>();
        services.AddScoped<MoveTaskHandler>();
        services.AddScoped<GetLeaderboardHandler>();
        services.AddScoped<GetChatThreadsHandler>();
        services.AddScoped<GetChatMessagesHandler>();
        services.AddScoped<SendChatMessageHandler>();
        services.AddScoped<MarkChatReadHandler>();
        services.AddScoped<GetJobsHandler>();
        services.AddScoped<GetJobHandler>();
        services.AddScoped<ApplyToJobHandler>();
        services.AddScoped<SubmitInterviewHandler>();
        services.AddScoped<GetMyCertificatesHandler>();
        services.AddScoped<VerifyCertificateHandler>();
        services.AddScoped<GetTracksHandler>();
        services.AddScoped<GetTrackHandler>();
        services.AddScoped<RecordVideoProgressHandler>();
        services.AddScoped<SubmitTrackQuizHandler>();
        services.AddScoped<SelectTrackHandler>();
        services.AddScoped<GetPlacementTestHandler>();
        services.AddScoped<CourseAccess>();
        services.AddScoped<GetTrackCoursesHandler>();
        services.AddScoped<GetLevelExamHandler>();
        services.AddScoped<SubmitLevelExamHandler>();
        services.AddScoped<SubmitPlacementTestHandler>();
        services.AddScoped<GetTrackLessonsHandler>();
        services.AddScoped<GetLessonHandler>();
        services.AddScoped<CompleteLessonStepHandler>();
        services.AddScoped<SubmitLessonQuizHandler>();
        services.AddScoped<GetAchievementsHandler>();
        services.AddScoped<GetMentorsHandler>();
        services.AddScoped<GetMentorHandler>();
        services.AddScoped<GetMyMentorHandler>();
        services.AddScoped<ChooseMentorHandler>();
        services.AddScoped<GetMentorSlotsHandler>();
        services.AddScoped<BookSessionHandler>();
        services.AddScoped<GetMySessionsHandler>();
        services.AddScoped<CancelSessionHandler>();
        services.AddScoped<SendAssistantMessageHandler>();
        services.AddScoped<GetAssistantConversationsHandler>();
        services.AddScoped<GetAssistantConversationHandler>();

        return services;
    }
}
