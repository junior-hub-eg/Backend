using JuniorHub.Infrastructure.Interns;
using JuniorHub.Infrastructure.Mentorship;
using JuniorHub.Infrastructure.Learning;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Assistant;
using JuniorHub.Application.Auth;
using JuniorHub.Application.Auth.Activation;
using JuniorHub.Application.Common;
using JuniorHub.Application.Discovery;
using JuniorHub.Application.Hub;
using JuniorHub.Application.Interns;
using JuniorHub.Application.Learning;
using JuniorHub.Application.Mentorship;
using JuniorHub.Application.Recruitment;
using JuniorHub.Application.Students;
using JuniorHub.Infrastructure.AssistantAi;
using JuniorHub.Infrastructure.Auth;
using JuniorHub.Infrastructure.DiscoveryAi;
using JuniorHub.Infrastructure.Email;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Persistence.Repositories;
using JuniorHub.Infrastructure.Security;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "JuniorHub";

    /// <summary>
    /// Registers implementations of the Application layer's interfaces. The connection string is read
    /// when the DbContext is first used, so tools and tests can build the app without a database.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, bool isProduction = false)
    {
        if (isProduction)
        {
            var connectionString = configuration.GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"Connection string '{ConnectionStringName}' is missing. Set ConnectionStrings__{ConnectionStringName} or use dotnet user-secrets.");
            ValidateProductionConnectionString(connectionString);
        }

        services.AddDbContext<JuniorHubDbContext>(options => options.UseSqlServer(
            configuration.GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"Connection string '{ConnectionStringName}' is missing. Set ConnectionStrings__{ConnectionStringName} or use dotnet user-secrets."),
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", JuniorHubDbContext.Schema)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<JuniorHubDbContext>());
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton(TimeProvider.System);

        services.Configure<XpOptions>(configuration.GetSection(XpOptions.SectionName));
        services.Configure<SiteOptions>(configuration.GetSection(SiteOptions.SectionName));
        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));
        services.AddScoped<IDemoDataService, DemoDataService>();
        services.Configure<ShowcaseOptions>(configuration.GetSection(ShowcaseOptions.SectionName));
        services.AddScoped<ShowcaseDataService>();
        services.AddScoped<JuniorHub.Application.MentorArea.IMentorAreaRepository, MentorAreaRepository>();
        services.AddScoped<JuniorHub.Application.MentorArea.IMonitorSquadLookup, MonitorSquadLookup>();
        services.AddScoped<JuniorHub.Application.MentorArea.IMentorAreaRepository2, MentorAreaRepository2>();
        // Redirects are not followed, so a link cannot lead the check to the private network (a 3xx counts as reachable).
        services.AddHttpClient<JuniorHub.Application.MentorArea.ILinkChecker, JuniorHub.Infrastructure.MentorArea.HttpLinkChecker>()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        // The Junior Hub GitHub App gives students access to their project's repositories (2 Dec 2026).
        services.Configure<JuniorHub.Infrastructure.Interns.GitHubOptions>(configuration.GetSection(JuniorHub.Infrastructure.Interns.GitHubOptions.SectionName));
        services.Configure<JuniorHub.Infrastructure.Interns.FigmaOptions>(configuration.GetSection(JuniorHub.Infrastructure.Interns.FigmaOptions.SectionName));
        services.AddHttpClient<JuniorHub.Application.Interns.IGitHubAccess, JuniorHub.Infrastructure.Interns.GitHubAppAccess>(c => c.Timeout = TimeSpan.FromSeconds(15));
        services.AddHttpClient<JuniorHub.Application.Interns.IFigmaApi, JuniorHub.Infrastructure.Interns.FigmaApiClient>(c => c.Timeout = TimeSpan.FromSeconds(20));
        services.AddSingleton<IAdminOwner, AdminOwner>();
        services.AddScoped<CatalogDataService>();

        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddScoped<IRefreshTokenStore, RefreshTokenStore>();
        services.AddScoped<JuniorHub.Application.Admin.Security.IAdminSecurityRepository, AdminSecurityRepository>();
        services.AddScoped<JuniorHub.Application.Admin.Security.ILoginAttemptLog, LoginAttemptLog>();
        services.AddOptions<OneTimeCodeOptions>().Bind(configuration.GetSection(OneTimeCodeOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddScoped<IOneTimeCodeStore, OneTimeCodeStore>();
        var smtp = configuration.GetSection(SmtpOptions.SectionName).Get<SmtpOptions>() ?? new SmtpOptions();
        services.AddOptions<SmtpOptions>().Bind(configuration.GetSection(SmtpOptions.SectionName)).ValidateDataAnnotations();
        if (smtp.Enabled)
        {
            services.AddOptions<SmtpOptions>().ValidateOnStart();
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        }
        else
        {
            if (isProduction)
                throw new InvalidOperationException("Email:Smtp:Enabled must be true in Production.");
            services.AddSingleton<IEmailSender, DemoEmailSender>();
        }
        if (isProduction && !smtp.EnableSsl)
            throw new InvalidOperationException("Email:Smtp:EnableSsl must be true in Production.");

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<JuniorHub.Application.Admin.IAdminRepository, AdminRepository>();
        services.AddScoped<JuniorHub.Application.Admin.IAdminMentorSessionsRepository, AdminMentorSessionsRepository>();
        services.AddScoped<JuniorHub.Application.Admin.IAdminRequestsRepository, AdminRequestsRepository>();
        services.AddScoped<JuniorHub.Application.Learning.ITrackChangeRequests, TrackChangeRequestRepository>();
        services.AddScoped<IMentorPoolRepository, MentorPoolRepository>();
        services.AddScoped<JuniorHub.Application.Teachers.IStudentPracticeReader, StudentPracticeReader>();
        services.AddScoped<JuniorHub.Application.TeachingAi.ITeachingAiRepository, TeachingAiRepository>();
        services.AddScoped<IMentorTrackRequestRepository, MentorTrackRequestRepository>();
        services.AddScoped<JuniorHub.Application.Admin.IAdminSquadsRepository, AdminSquadsRepository>();
        services.AddScoped<JuniorHub.Application.Platform.IAnnouncementRepository, AnnouncementRepository>();
        services.AddScoped<ISubmissionsReader, SubmissionsReader>();
        services.AddScoped<JuniorHub.Application.Admin.ISystemReportReader, SystemReportReader>();
        services.AddScoped<JuniorHub.Application.Reports.IReportsReader, ReportsReader>();
        services.AddScoped<JuniorHub.Application.Admin.IAdminRewardsRepository, AdminRewardsRepository>();
        services.AddScoped<IXpRules, XpRuleService>();
        services.AddScoped<JuniorHub.Application.Auth.Registration.ISignupRepository, SignupRepository>();
        services.AddScoped<JuniorHub.Application.Teachers.ITeacherRepository, TeacherRepository>();
        services.AddScoped<JuniorHub.Application.Teachers.ITeachingRepository, TeachingRepository>();
        services.AddScoped<JuniorHub.Application.Teachers.ITeacherWorkspaceRepository, TeacherWorkspaceRepository>();
        services.AddSingleton<JuniorHub.Application.Platform.IPlatformSettings, PlatformSettingsStore>();
        services.AddScoped<IStudentRepository, StudentRepository>();
        /*
         * mh
         * The following are the repositories that are used by the application layer. They are registered as scoped services,
         * which means that a new instance is created for each request. This is important because the DbContext is also
         * registered as a scoped service, and we want to ensure that each repository has its own instance of the DbContext.
         */
        services.AddScoped(
            typeof(IBaseRepository<>),
            typeof(BaseRepository<>));
        /**/
        services.AddScoped<IActivationInviteRepository, ActivationInviteRepository>();
        services.AddScoped<IDiscoveryRepository, DiscoveryRepository>();
        services.AddScoped<IStudentProjectsReader, StudentProjectsReader>();
        services.AddScoped<IInternsRepository, InternsRepository>();
        services.AddScoped<IWorkActivityRepository, WorkActivityRepository>();
        services.AddScoped<IInternWatchRepository, InternWatchRepository>();
        services.AddScoped<ILeaveRepository, LeaveRepository>();
        services.AddScoped<ISubmissionExtrasRepository, SubmissionExtrasRepository>();
        services.AddScoped<IProjectClockRepository, ProjectClockRepository>();
        services.AddScoped<IProjectsRepository, ProjectsRepository>();
        services.AddSingleton<IPlacementQuestions, PlacementQuestions>();
        services.AddSingleton<ILevelExams, LevelExams>();
        services.AddSingleton<IMentorSchedules, MentorSchedules>();
        services.AddSingleton<IProjectCatalog, ProjectCatalog>();
        services.AddScoped<ILearningRepository, LearningRepository>();
        services.AddScoped<IMentorshipRepository, MentorshipRepository>();
        services.AddScoped<JuniorHub.Application.Mentorship.IMonitorDashboardRepository, MonitorDashboardRepository>();
        services.AddScoped<JuniorHub.Application.Admin.IAdminSubmissionsAndRolesRepository, AdminSubmissionsAndRolesRepository>();
        services.AddScoped<JuniorHub.Application.Admin.IAdminAccessRepository, AdminAccessRepository>();
        services.AddScoped<JuniorHub.Application.Admin.IDashboardRoleReader, DashboardRoleReader>();
        services.AddScoped<JuniorHub.Application.Teachers.ITeacherCurriculumRepository, TeacherCurriculumRepository>();
        services.AddScoped<IRecruitmentRepository, RecruitmentRepository>();
        services.AddScoped<JuniorHub.Application.Certificates.ITrackCertificateRepository, TrackCertificateRepository>();
        services.AddScoped<JuniorHub.Application.Platform.INotificationRepository, NotificationRepository>();
        services.Configure<JuniorHub.Application.Reports.ReportEmailOptions>(configuration.GetSection(JuniorHub.Application.Reports.ReportEmailOptions.SectionName));
        services.AddScoped<JuniorHub.Application.Reports.IReportScheduleRepository, ReportScheduleRepository>();
        services.AddScoped<JuniorHub.Application.Reports.IReportSummaryReader, ReportSummaryReader>();

        // Track Discovery: the in-process mock until the AI service is ready, then DiscoveryAi__Mode=Http.
        services.Configure<DiscoveryOptions>(configuration.GetSection(DiscoveryOptions.SectionName));
        services.AddOptions<DiscoveryAiOptions>().Bind(configuration.GetSection(DiscoveryAiOptions.SectionName)).ValidateDataAnnotations();
        var ai = configuration.GetSection(DiscoveryAiOptions.SectionName).Get<DiscoveryAiOptions>() ?? new DiscoveryAiOptions();
        if (isProduction)
        {
            if (ai.Mode != DiscoveryAiMode.Http)
                throw new InvalidOperationException("DiscoveryAi:Mode must be Http in Production.");
            if (string.IsNullOrWhiteSpace(ai.BaseUrl) || string.IsNullOrWhiteSpace(ai.SigningKeyPem))
                throw new InvalidOperationException("DiscoveryAi:BaseUrl and DiscoveryAi:SigningKeyPem must be set in Production.");
        }
        if (ai.Mode == DiscoveryAiMode.Http)
        {
            services.AddSingleton<ServiceTokenSigner>();
            services.AddHttpClient<IDiscoveryAiClient, HttpDiscoveryAiClient>(http =>
            {
                http.BaseAddress = new Uri((ai.BaseUrl ?? throw new InvalidOperationException("DiscoveryAi:BaseUrl is not set.")).TrimEnd('/') + "/");
                http.Timeout = Timeout.InfiniteTimeSpan; // each call sets its own timeout
            });
        }
        else
        {
            services.AddSingleton<IDiscoveryAiClient, MockDiscoveryAiClient>();
        }
        services.AddScoped<IHubReader, HubReader>();

        AddAssistant(services, configuration, isProduction);
        AddTeachingAi(services, configuration, isProduction);

        return services;
    }

    /// <summary>
    /// Student assistant (docs/assistant-ai-contract.md): conversations in the database, replies from the Assistant AI
    /// service. The in-process mock in development. In Production, until AssistantAi:BaseUrl and AssistantAi:SigningKeyPem
    /// are set, the chat answers with the prepared fallback reply instead of stopping the whole API.
    /// </summary>
    private static void AddAssistant(IServiceCollection services, IConfiguration configuration, bool isProduction)
    {
        services.Configure<AssistantOptions>(configuration.GetSection(AssistantOptions.SectionName));
        services.AddScoped<IAssistantRepository, AssistantRepository>();

        // The one chat of every dashboard (27 Oct 2026)
        services.Configure<Chat.ChatOptions>(configuration.GetSection(Chat.ChatOptions.SectionName));
        services.AddScoped<JuniorHub.Application.Chat.IChatRepository, ChatRepository>();
        services.AddSingleton<JuniorHub.Application.Chat.IChatFileStore, Chat.DiskChatFileStore>();
        services.AddSingleton<JuniorHub.Application.Chat.IChatLinkSigner, Chat.HmacChatLinkSigner>();
        // Links to the site itself (its AllowedOrigins) and to ChatSafety:AllowedHosts pass the safety check.
        services.AddSingleton(new JuniorHub.Application.Chat.ChatSafety(
            (configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [])
            .Concat(configuration.GetSection($"{JuniorHub.Application.Chat.ChatSafetyOptions.SectionName}:AllowedHosts").Get<string[]>() ?? [])));
        services.AddScoped<IAssistantContextReader, AssistantContextReader>();

        services.AddOptions<AssistantAiOptions>().Bind(configuration.GetSection(AssistantAiOptions.SectionName)).ValidateDataAnnotations();
        var ai = configuration.GetSection(AssistantAiOptions.SectionName).Get<AssistantAiOptions>() ?? new AssistantAiOptions();
        var configured = !string.IsNullOrWhiteSpace(ai.BaseUrl) && !string.IsNullOrWhiteSpace(ai.SigningKeyPem);

        if (configured && (ai.Mode == AssistantAiMode.Http || isProduction))
        {
            services.AddSingleton<AssistantTokenSigner>();
            services.AddHttpClient<IAssistantAiClient, HttpAssistantAiClient>(http =>
            {
                http.BaseAddress = new Uri(ai.BaseUrl!.TrimEnd('/') + "/");
                http.Timeout = Timeout.InfiniteTimeSpan; // the client sets its own timeout
            });
        }
        else if (isProduction || ai.Mode == AssistantAiMode.Http)
        {
            services.AddSingleton<IAssistantAiClient, UnavailableAssistantAiClient>();
        }
        else
        {
            services.AddSingleton<IAssistantAiClient, MockAssistantAiClient>();
        }
    }

    /// <summary>
    /// The teaching AI (review notes of 25 Oct 2026): the mock in development and tests; over HTTP once TeachingAi:BaseUrl
    /// and TeachingAi:SigningKeyPem are set; in Production without them the features answer AI_UNAVAILABLE.
    /// </summary>
    private static void AddTeachingAi(IServiceCollection services, IConfiguration configuration, bool isProduction)
    {
        services.AddOptions<JuniorHub.Infrastructure.TeachingAi.TeachingAiOptions>()
            .Bind(configuration.GetSection(JuniorHub.Infrastructure.TeachingAi.TeachingAiOptions.SectionName)).ValidateDataAnnotations();
        var ai = configuration.GetSection(JuniorHub.Infrastructure.TeachingAi.TeachingAiOptions.SectionName)
            .Get<JuniorHub.Infrastructure.TeachingAi.TeachingAiOptions>() ?? new JuniorHub.Infrastructure.TeachingAi.TeachingAiOptions();
        var configured = !string.IsNullOrWhiteSpace(ai.BaseUrl) && !string.IsNullOrWhiteSpace(ai.SigningKeyPem);
        var http = ai.Mode == JuniorHub.Infrastructure.TeachingAi.TeachingAiMode.Http;

        // A configured service is always used, whatever the environment (the live server runs as Demo, 26 Oct 2026).
        if (configured)
        {
            services.AddSingleton<JuniorHub.Infrastructure.TeachingAi.TeachingTokenSigner>();
            services.AddHttpClient<JuniorHub.Application.TeachingAi.ITeachingAiClient, JuniorHub.Infrastructure.TeachingAi.HttpTeachingAiClient>(client =>
            {
                client.BaseAddress = new Uri(ai.BaseUrl!.TrimEnd('/') + "/");
                client.Timeout = Timeout.InfiniteTimeSpan;
            });
        }
        else if (isProduction || http)
        {
            services.AddSingleton<JuniorHub.Application.TeachingAi.ITeachingAiClient, JuniorHub.Infrastructure.TeachingAi.UnavailableTeachingAiClient>();
        }
        else
        {
            services.AddSingleton<JuniorHub.Application.TeachingAi.ITeachingAiClient, JuniorHub.Infrastructure.TeachingAi.MockTeachingAiClient>();
        }
    }

    private static void ValidateProductionConnectionString(string connectionString)
    {
        var builder = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = connectionString };
        if (builder.TryGetValue("Encrypt", out var encrypt) && string.Equals(Convert.ToString(encrypt), "false", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The production SQL connection must use encryption (Encrypt=True or Strict).");
        if (builder.TryGetValue("TrustServerCertificate", out var trustCertificate) && bool.TryParse(Convert.ToString(trustCertificate), out var trusted) && trusted)
            throw new InvalidOperationException("TrustServerCertificate must be false in Production. Configure a valid database certificate.");
    }
}
