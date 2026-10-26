using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Platform;
using Microsoft.Extensions.Options;

namespace JuniorHub.Application.Reports;

internal static class ReportScheduleErrors
{
    public static readonly Error NotFound = new("USER_NOT_FOUND", "Your account was not found.", ErrorType.NotFound);
    public static readonly Error NotAllowed = new("FORBIDDEN", "Only admins, mentors and teachers get report emails.", ErrorType.Forbidden);

    public static Error SentRecently(int retryAfterSeconds) => new("REPORT_SENT_RECENTLY",
        "A report was emailed to you a few minutes ago. Please wait before sending another one.", ErrorType.TooManyRequests,
        new Dictionary<string, object?> { ["retryAfterSeconds"] = retryAfterSeconds });

    public static bool CanReceive(UserRole role) => role is UserRole.Admin or UserRole.Mentor or UserRole.Teacher;
}

internal static class ReportScheduleViews
{
    /// <summary>The saved schedule, or the defaults (off, weekly on Sunday, the 1st, the site language) when there is none.</summary>
    public static ReportScheduleDto ToDto(ReportSchedule? schedule, ReportRecipient recipient, string? preferredLanguage, DateTime nowUtc) =>
        schedule is null
            ? new ReportScheduleDto(false, nameof(ReportFrequency.Weekly), 0, 1, ReportSchedule.NormalizeLanguage(preferredLanguage), recipient.Email, null, null)
            : new ReportScheduleDto(schedule.Enabled, schedule.Frequency.ToString(), schedule.DayOfWeek, schedule.DayOfMonth, schedule.Language,
                recipient.Email, schedule.LastSentUtc,
                ReportScheduleRules.NextSendUtc(schedule.Enabled, schedule.Frequency, schedule.DayOfWeek, schedule.DayOfMonth, schedule.LastSentUtc,
                    schedule.UpdatedUtc, nowUtc));
}

/// <summary>GET me/report-schedule.</summary>
public sealed class GetReportScheduleHandler(IReportScheduleRepository repo, TimeProvider clock)
{
    public async Task<Result<ReportScheduleDto>> HandleAsync(Guid userId, string? preferredLanguage, CancellationToken cancellationToken)
    {
        var recipient = await repo.GetRecipientAsync(userId, cancellationToken);
        if (recipient is null) return ReportScheduleErrors.NotFound;
        if (!ReportScheduleErrors.CanReceive(recipient.Role)) return ReportScheduleErrors.NotAllowed;
        var schedule = await repo.GetAsync(userId, cancellationToken);
        return ReportScheduleViews.ToDto(schedule, recipient, preferredLanguage, clock.GetUtcNow().UtcDateTime);
    }
}

internal sealed class UpdateReportScheduleValidator : AbstractValidator<UpdateReportScheduleRequest>
{
    public UpdateReportScheduleValidator()
    {
        RuleFor(x => x.Enabled).NotNull().WithMessage("Choose whether the report emails are on.");
        RuleFor(x => x.Frequency).NotEmpty().Must(f => Enum.TryParse<ReportFrequency>(f, true, out var v) && Enum.IsDefined(v))
            .WithMessage("Frequency must be Weekly or Monthly.");
        RuleFor(x => x.DayOfWeek).InclusiveBetween(0, 6).When(x => x.DayOfWeek is not null)
            .WithMessage("The day of the week must be 0 (Sunday) to 6 (Saturday).");
        RuleFor(x => x.DayOfMonth).InclusiveBetween(ReportSchedule.MinDayOfMonth, ReportSchedule.MaxDayOfMonth).When(x => x.DayOfMonth is not null)
            .WithMessage("The day of the month must be 1 to 28.");
        RuleFor(x => x.Language).Must(l => l is null || l.Trim().ToLowerInvariant() is "en" or "ar")
            .WithMessage("The language must be en or ar.");
    }
}

/// <summary>PUT me/report-schedule: saves the schedule; days left out keep their saved (or default) value.</summary>
public sealed class UpdateReportScheduleHandler(
    IReportScheduleRepository repo, IUnitOfWork unitOfWork, IValidator<UpdateReportScheduleRequest> validator, TimeProvider clock)
{
    public async Task<Result<ReportScheduleDto>> HandleAsync(
        Guid userId, UpdateReportScheduleRequest request, string? preferredLanguage, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var recipient = await repo.GetRecipientAsync(userId, cancellationToken);
        if (recipient is null) return ReportScheduleErrors.NotFound;
        if (!ReportScheduleErrors.CanReceive(recipient.Role)) return ReportScheduleErrors.NotAllowed;

        var now = clock.GetUtcNow().UtcDateTime;
        var schedule = await repo.GetAsync(userId, cancellationToken);
        if (schedule is null)
        {
            schedule = new ReportSchedule(userId, request.Language ?? preferredLanguage ?? "en", now);
            repo.Add(schedule);
        }
        schedule.Change(request.Enabled!.Value, Enum.Parse<ReportFrequency>(request.Frequency!, true),
            request.DayOfWeek ?? schedule.DayOfWeek, request.DayOfMonth ?? schedule.DayOfMonth, request.Language ?? schedule.Language, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ReportScheduleViews.ToDto(schedule, recipient, preferredLanguage, now);
    }
}

/// <summary>Builds a user's report for a period and emails it.</summary>
public sealed class ReportMailer(IReportSummaryReader reader, IEmailSender emails, IOptions<ReportEmailOptions> options)
{
    public async Task SendAsync(ReportRecipient recipient, ReportFrequency frequency, string language, ReportPeriod period, DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var metrics = await reader.GetAsync(recipient, period, nowUtc, cancellationToken);
        var url = recipient.Role switch
        {
            UserRole.Admin => options.Value.AdminReportUrl,
            UserRole.Mentor => options.Value.MentorReportUrl,
            _ => options.Value.TeacherReportUrl,
        };
        await emails.SendAsync(ReportEmailComposer.Compose(recipient, frequency, language, period, metrics, url), cancellationToken);
    }
}

/// <summary>
/// POST me/report-schedule/send-now: the report of the last week (or month, as the schedule says) up to now, at most
/// once every 10 minutes. It counts as the last email sent.
/// </summary>
public sealed class SendReportNowHandler(IReportScheduleRepository repo, IUnitOfWork unitOfWork, ReportMailer mailer, TimeProvider clock)
{
    public static readonly TimeSpan MinInterval = TimeSpan.FromMinutes(10);

    public async Task<Result<bool>> HandleAsync(Guid userId, string? preferredLanguage, CancellationToken cancellationToken)
    {
        var recipient = await repo.GetRecipientAsync(userId, cancellationToken);
        if (recipient is null) return ReportScheduleErrors.NotFound;
        if (!ReportScheduleErrors.CanReceive(recipient.Role)) return ReportScheduleErrors.NotAllowed;

        var now = clock.GetUtcNow().UtcDateTime;
        var schedule = await repo.GetAsync(userId, cancellationToken);
        if (schedule?.LastSentUtc is { } last && now - last < MinInterval)
            return ReportScheduleErrors.SentRecently((int)Math.Ceiling((MinInterval - (now - last)).TotalSeconds));

        if (schedule is null)
        {
            schedule = new ReportSchedule(userId, preferredLanguage ?? "en", now);
            repo.Add(schedule);
        }
        await mailer.SendAsync(recipient, schedule.Frequency, schedule.Language, ReportScheduleRules.PeriodEnding(schedule.Frequency, now), now,
            cancellationToken);
        schedule.MarkSent(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>Sends every scheduled report that is due (the background service calls it every 15 minutes).</summary>
public sealed class DueReportSender(IReportScheduleRepository repo, IUnitOfWork unitOfWork, ReportMailer mailer, TimeProvider clock)
{
    /// <summary>One user's report failing (for example the mail server refusing it) does not stop the others; it is passed to <paramref name="onError"/>.</summary>
    /// <returns>How many reports were sent.</returns>
    public async Task<int> SendDueAsync(Action<Guid, Exception>? onError, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var sent = 0;
        foreach (var schedule in await repo.GetEnabledAsync(cancellationToken))
        {
            if (!ReportScheduleRules.IsDue(schedule.Enabled, schedule.Frequency, schedule.DayOfWeek, schedule.DayOfMonth, schedule.LastSentUtc,
                    schedule.UpdatedUtc, now))
                continue;
            try
            {
                var recipient = await repo.GetRecipientAsync(schedule.UserId, cancellationToken);
                if (recipient is null || !recipient.IsActive || !ReportScheduleErrors.CanReceive(recipient.Role)) continue;

                var end = ReportScheduleRules.LatestOccurrenceUtc(schedule.Frequency, schedule.DayOfWeek, schedule.DayOfMonth, now);
                await mailer.SendAsync(recipient, schedule.Frequency, schedule.Language, ReportScheduleRules.PeriodEnding(schedule.Frequency, end), now,
                    cancellationToken);
                schedule.MarkSent(now);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                sent++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                onError?.Invoke(schedule.UserId, exception);
            }
        }
        return sent;
    }
}
