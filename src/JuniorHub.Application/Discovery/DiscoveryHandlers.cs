using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Common;
using JuniorHub.Domain.Discovery;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;
using Microsoft.Extensions.Options;

namespace JuniorHub.Application.Discovery;

/// <summary>FR-DISC-01, FR-DISC-02: start an interview and get question 1, or resume the one in progress.</summary>
public sealed class StartInterviewHandler(
    ICurrentStudent currentStudent,
    IStudentRepository students,
    IDiscoveryRepository interviews,
    IDiscoveryAiClient ai,
    IUnitOfWork unitOfWork,
    IOptions<DiscoveryOptions> options,
    TimeProvider clock)
{
    public async Task<Result<StartInterviewResponse>> HandleAsync(StartInterviewRequest request, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        var existing = await interviews.GetInProgressAsync(student.Id, cancellationToken);
        if (existing is not null)
        {
            if (!request.StartAgain) return DiscoveryViews.Resume(existing, settings);
            existing.Abandon();
        }

        var tracks = await interviews.GetTracksAsync(cancellationToken);
        var chosen = request.Path == DiscoveryPath.KnowsTrack
            ? tracks.FirstOrDefault(t => string.Equals(t.Code, request.TrackCode?.Trim(), StringComparison.OrdinalIgnoreCase))
            : null;
        if (request.Path == DiscoveryPath.KnowsTrack && chosen is null) return DiscoveryErrors.UnknownTrack;

        var now = clock.GetUtcNow().UtcDateTime;
        var interview = new DiscoveryInterview(student.Id, now, settings.MaxQuestions, request.Path, chosen?.Id);
        interviews.Add(interview);

        var turn = await ai.TurnAsync(
            new AiTurnRequest(interview.Id, student.StudentRef, student.Grade, DiscoveryViews.ForAi(tracks), [], null, settings.MaxQuestions,
                Speak: true, interview.Path, chosen?.Code),
            cancellationToken);

        var question = turn.Value?.NextQuestion is { } aiQuestion
            ? interview.AskQuestion(aiQuestion.Text, QuestionSource.Ai, now)
            : interview.AskQuestion(DiscoveryViews.FixedQuestion(settings, 0), QuestionSource.FixedList, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var audio = turn.Value?.NextQuestion;
        return new StartInterviewResponse(interview.Id, false, settings.MaxQuestions, settings.MaxMinutes, 0, false,
            new QuestionDto(question.OrderIndex, question.QuestionText,
                question.QuestionSource == QuestionSource.Ai ? audio?.AudioBase64 : null,
                question.QuestionSource == QuestionSource.Ai ? audio?.AudioMimeType : null),
            interview.Path.ToString());
    }
}

/// <summary>FR-DISC-03 to FR-DISC-07: store an answer and get the next question.</summary>
public sealed class SubmitAnswerHandler(
    ICurrentStudent currentStudent,
    IStudentRepository students,
    IDiscoveryRepository interviews,
    IDiscoveryAiClient ai,
    IUnitOfWork unitOfWork,
    IOptions<DiscoveryOptions> options,
    TimeProvider clock)
{
    public const int MaxTextLength = 1000;
    public const int MaxAudioBytes = 10 * 1024 * 1024;
    public static readonly string[] AudioTypes = ["audio/webm", "audio/ogg", "audio/wav", "audio/x-wav", "audio/wave", "audio/mp4", "audio/mpeg"];

    public async Task<Result<SubmitAnswerResponse>> HandleAsync(Guid interviewId, SubmitAnswerInput input, CancellationToken cancellationToken)
    {
        if (Validate(input) is { } invalid) return invalid;

        var settings = options.Value;
        var interview = await interviews.GetAsync(interviewId, currentStudent.Id, cancellationToken);
        if (interview is null) return DiscoveryErrors.NotFound;
        if (interview.Status != InterviewStatus.InProgress) return DiscoveryErrors.NotInProgress;

        var current = interview.Current;
        if (current is null || current.IsAnswered || current.OrderIndex != input.OrderIndex) return DiscoveryErrors.WrongQuestion;

        var student = (await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken))!;
        var now = clock.GetUtcNow().UtcDateTime;
        var isVoice = input.Audio is not null;
        var text = input.Text?.Trim();

        // FR-DISC-07: no new question after the last one or once the time is up.
        var answeredAfter = interview.AnsweredCount + 1;
        var wantNext = answeredAfter < interview.MaxQuestions && !interview.IsTimeUp(now, TimeSpan.FromMinutes(settings.MaxMinutes));

        var tracks = await interviews.GetTracksAsync(cancellationToken);
        var turn = await ai.TurnAsync(new AiTurnRequest(
            interview.Id, student.StudentRef, student.Grade, DiscoveryViews.ForAi(tracks), DiscoveryViews.History(interview),
            new AiAnswer(current.OrderIndex, current.QuestionText, input.Audio, NormalizeMime(input.AudioMimeType), isVoice ? null : text),
            interview.MaxQuestions, Speak: wantNext, interview.Path, DiscoveryViews.ChosenCode(interview, tracks)), cancellationToken);

        var transcript = turn.Succeeded ? turn.Value!.AnsweredTranscript?.Trim() : null;
        if (!isVoice) transcript = string.IsNullOrEmpty(transcript) ? text : transcript;

        // FR-DISC-06: a voice answer that could not be processed is typed again; nothing is stored.
        if (isVoice && string.IsNullOrWhiteSpace(transcript))
            return new SubmitAnswerResponse(null, null, false, interview.CanFinishEarly, RetryAsText: true);

        interview.Answer(current.OrderIndex, transcript!, isVoice ? AnswerMode.Voice : AnswerMode.Text, now);

        QuestionDto? next = null;
        if (wantNext && !(turn.Value?.Finished ?? false))
        {
            var aiQuestion = turn.Value?.NextQuestion;
            var asked = aiQuestion is not null
                ? interview.AskQuestion(aiQuestion.Text, QuestionSource.Ai, now)
                : interview.AskQuestion(DiscoveryViews.FixedQuestion(settings, answeredAfter), QuestionSource.FixedList, now);
            next = new QuestionDto(asked.OrderIndex, asked.QuestionText, aiQuestion?.AudioBase64, aiQuestion?.AudioMimeType);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new SubmitAnswerResponse(new AnsweredDto(current.OrderIndex, transcript!), next, next is null, interview.CanFinishEarly, false);
    }

    private static Error? Validate(SubmitAnswerInput input)
    {
        var errors = new Dictionary<string, string[]>();
        var hasText = !string.IsNullOrWhiteSpace(input.Text);
        var hasAudio = input.Audio is { Length: > 0 };

        if (hasText == hasAudio) errors["answer"] = ["Send either a voice answer or a typed answer."];
        if (hasText && input.Text!.Trim().Length > MaxTextLength) errors["text"] = [$"Keep your answer under {MaxTextLength} characters."];
        if (hasAudio && input.Audio!.Length > MaxAudioBytes) errors["audio"] = ["This recording is too long. Keep answers under 2 minutes."];
        if (hasAudio && !AudioTypes.Contains(NormalizeMime(input.AudioMimeType)))
            errors["audio"] = ["This recording format is not supported. Try again or type your answer."];
        if (input.OrderIndex < 1) errors["orderIndex"] = ["The question number is missing."];

        return errors.Count == 0 ? null : Error.Validation(errors);
    }

    /// <summary>"audio/webm;codecs=opus" → "audio/webm".</summary>
    private static string? NormalizeMime(string? mime) => mime?.Split(';')[0].Trim().ToLowerInvariant();
}

/// <summary>FR-DISC-07 to FR-DISC-10: end the interview and get the top 3 with a level each, or the fallback.</summary>
public sealed class FinishInterviewHandler(
    ICurrentStudent currentStudent,
    IStudentRepository students,
    IDiscoveryRepository interviews,
    IDiscoveryAiClient ai,
    IUnitOfWork unitOfWork,
    IOptions<DiscoveryOptions> options,
    TimeProvider clock)
{
    public async Task<Result<DiscoveryResultResponse>> HandleAsync(Guid interviewId, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var interview = await interviews.GetAsync(interviewId, currentStudent.Id, cancellationToken);
        if (interview is null) return DiscoveryErrors.NotFound;

        var tracks = await interviews.GetTracksAsync(cancellationToken);
        if (interview.Status == InterviewStatus.Completed) return DiscoveryViews.Result(interview, tracks); // asking twice is fine
        if (interview.Status != InterviewStatus.InProgress) return DiscoveryErrors.NotInProgress;

        var now = clock.GetUtcNow().UtcDateTime;
        if (!interview.AllQuestionsAnswered && !interview.CanFinishEarly && !interview.IsTimeUp(now, TimeSpan.FromMinutes(settings.MaxMinutes)))
            return DiscoveryErrors.NotEnoughAnswers;

        var student = (await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken))!;
        var aiResult = interview.AnsweredCount == 0
            ? AiCallResult<AiResult>.Failed("no answers")
            : await ai.ResultAsync(new AiResultRequest(
                interview.Id, student.StudentRef, student.Grade, DiscoveryViews.ForAi(tracks), DiscoveryViews.History(interview),
                interview.Path, DiscoveryViews.ChosenCode(interview, tracks)), cancellationToken);

        var (recommendations, summary, source) = FromAi(interview, aiResult.Value, tracks) is { } fromAi
            ? (fromAi, aiResult.Value!.Summary, ResultSource.Ai)
            : (Fallback(interview, settings, tracks), settings.FallbackSummary, ResultSource.Fallback);

        interview.Complete(recommendations, summary, source,
            source == ResultSource.Ai ? aiResult.Value!.PromptVersion : null,
            source == ResultSource.Ai ? aiResult.Value!.ModelId : null, now);
        interviews.AddActivity(new ActivityEvent(student.Id, student.SchoolId, ActivityType.DiscoveryCompleted,
            "Completed Track Discovery", interview.Id, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return DiscoveryViews.Result(interview, tracks);
    }

    /// <summary>
    /// FR-DISC-08: exactly 3 distinct known tracks, ranks 1–3, match % descending, a level and reasons each, and the
    /// interview's path rules. Otherwise null.
    /// </summary>
    private static IReadOnlyList<TrackRecommendation>? FromAi(DiscoveryInterview interview, AiResult? result, IReadOnlyList<TrackInfo> tracks)
    {
        if (result is null || string.IsNullOrWhiteSpace(result.Summary)) return null;
        var byCode = tracks.ToDictionary(t => t.Code, StringComparer.OrdinalIgnoreCase);

        var ordered = result.Recommendations.OrderBy(r => r.Rank).ToList();
        if (!ordered.Select(r => r.Rank).SequenceEqual([1, 2, 3]) || ordered.Any(r => !byCode.ContainsKey(r.TrackCode))) return null;
        if (ordered.Any(r => r.Reason.Length > 300 || r.LevelReason.Length > 300)) return null;

        var recommendations = ordered
            .Select(r => new TrackRecommendation(byCode[r.TrackCode].Id, r.MatchPercent, r.Reason, r.Level,
                string.IsNullOrWhiteSpace(r.LevelReason) ? DefaultLevelReason(r.Level) : r.LevelReason))
            .ToList();
        if (interview.ChosenTrackId is { } chosenId) recommendations = ChosenFirst(chosenId, recommendations);
        try
        {
            return interview.ApplyPathRules(recommendations);
        }
        catch (DomainException)
        {
            return null;
        }
    }

    /// <summary>The AI service does not always explain the level (its current contract has none): a plain reason instead.</summary>
    private static string DefaultLevelReason(TrackLevel level) => level switch
    {
        TrackLevel.Beginner => "You will start from the first steps.",
        TrackLevel.Intermediate => "You already know the basics, so you will start from the middle.",
        _ => "You already know a lot, so you will start from the advanced lessons.",
    };

    /// <summary>
    /// KnowsTrack: the chosen track first, with the AI's level and reason when the AI ranked it, then the AI's two best
    /// other tracks to explore. The AI service may rank the chosen track lower or leave it out.
    /// </summary>
    private static List<TrackRecommendation> ChosenFirst(Guid chosenId, List<TrackRecommendation> fromAi)
    {
        var chosen = fromAi.FirstOrDefault(r => r.TrackId == chosenId);
        var top = Math.Max(fromAi.Max(r => r.MatchPercent), chosen?.MatchPercent ?? 0);
        var first = chosen is null
            ? new TrackRecommendation(chosenId, top, "This is the track you told us you want.", TrackLevel.Beginner, DefaultLevelReason(TrackLevel.Beginner))
            : chosen with { MatchPercent = top };
        return [first, .. fromAi.Where(r => r.TrackId != chosenId).Take(2)];
    }

    /// <summary>The prepared result. On the KnowsTrack path the chosen track goes first, so the student still gets the track they asked for.</summary>
    private static IReadOnlyList<TrackRecommendation> Fallback(DiscoveryInterview interview, DiscoveryOptions settings, IReadOnlyList<TrackInfo> tracks)
    {
        var byCode = tracks.ToDictionary(t => t.Code, StringComparer.OrdinalIgnoreCase);
        var prepared = settings.FallbackResult
            .Select(f => new TrackRecommendation(
                byCode.TryGetValue(f.TrackCode, out var t) ? t.Id : throw new InvalidOperationException($"Fallback track {f.TrackCode} does not exist."),
                f.MatchPercent, f.Reason, f.Level, f.LevelReason))
            .ToList();

        if (interview.ChosenTrackId is { } chosenId && prepared[0].TrackId != chosenId)
        {
            var others = prepared.Where(r => r.TrackId != chosenId).Take(2).ToList();
            prepared =
            [
                new(chosenId, prepared[0].MatchPercent, "This is the track you told us you want.", TrackLevel.Beginner, "You will start from the first steps."),
                others[0] with { MatchPercent = prepared[1].MatchPercent },
                others[1] with { MatchPercent = prepared[2].MatchPercent },
            ];
        }
        return interview.ApplyPathRules(prepared);
    }
}

/// <summary>FR-DISC-01: abandon an interview in progress (US-11 "Start again").</summary>
public sealed class AbandonInterviewHandler(ICurrentStudent currentStudent, IDiscoveryRepository interviews, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid interviewId, CancellationToken cancellationToken)
    {
        var interview = await interviews.GetAsync(interviewId, currentStudent.Id, cancellationToken);
        if (interview is null) return DiscoveryErrors.NotFound;
        if (interview.Status != InterviewStatus.InProgress) return DiscoveryErrors.NotInProgress;

        interview.Abandon();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>US-11, US-12: what Courses shows on opening.</summary>
public sealed class GetCurrentDiscoveryHandler(ICurrentStudent currentStudent, IDiscoveryRepository interviews, IOptions<DiscoveryOptions> options)
{
    public async Task<Result<CurrentDiscoveryResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        if (await interviews.GetInProgressAsync(currentStudent.Id, cancellationToken) is { } inProgress)
            return new CurrentDiscoveryResponse("InProgress", DiscoveryViews.Resume(inProgress, options.Value), null);

        if (await interviews.GetLatestCompletedAsync(currentStudent.Id, cancellationToken) is { } completed)
            return new CurrentDiscoveryResponse("Completed", null,
                DiscoveryViews.Result(completed, await interviews.GetTracksAsync(cancellationToken)));

        return new CurrentDiscoveryResponse("None", null, null);
    }
}

internal static class DiscoveryViews
{
    public static IReadOnlyList<AiTrack> ForAi(IReadOnlyList<TrackInfo> tracks) =>
        tracks.Select(t => new AiTrack(t.Code, t.Name, t.Profile)).ToList();

    public static IReadOnlyList<AiExchange> History(DiscoveryInterview interview) =>
        interview.Answers.Where(a => a.IsAnswered).OrderBy(a => a.OrderIndex).Select(a => new AiExchange(a.OrderIndex, a.QuestionText, a.Transcript!)).ToList();

    public static string? ChosenCode(DiscoveryInterview interview, IReadOnlyList<TrackInfo> tracks) =>
        interview.ChosenTrackId is { } id ? tracks.First(t => t.Id == id).Code : null;

    public static string FixedQuestion(DiscoveryOptions settings, int index) =>
        settings.FixedQuestions[Math.Min(index, settings.FixedQuestions.Length - 1)];

    /// <summary>The interview in progress, at its current question. Question audio is not stored, so a resumed question is text only.</summary>
    public static StartInterviewResponse Resume(DiscoveryInterview interview, DiscoveryOptions settings)
    {
        var current = interview.Current!;
        return new StartInterviewResponse(interview.Id, true, interview.MaxQuestions, settings.MaxMinutes, interview.AnsweredCount,
            interview.CanFinishEarly, new QuestionDto(current.OrderIndex, current.QuestionText, null, null), interview.Path.ToString());
    }

    public static DiscoveryResultResponse Result(DiscoveryInterview interview, IReadOnlyList<TrackInfo> tracks)
    {
        var byId = tracks.ToDictionary(t => t.Id);
        return new DiscoveryResultResponse(interview.Id, interview.AiSummary,
            interview.Recommendations.OrderBy(r => r.Rank)
                .Select(r => new RecommendationDto(r.Rank, byId[r.TrackId].Code, byId[r.TrackId].Name, r.MatchPercent, r.Reason,
                    r.Level.ToString(), r.LevelReason))
                .ToList(),
            interview.CompletedUtc!.Value);
    }
}
