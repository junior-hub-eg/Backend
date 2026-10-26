using System.Text.RegularExpressions;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Teaching;

namespace JuniorHub.Application.TeachingAi;

/// <summary>
/// The grammar coach's topic list, kept in the database so the admin can add, edit and order topics without a code change
/// (Grammar Coach user stories US-01, 26 Oct 2026). The first read adds the default topics.
/// </summary>
public static class GrammarCatalog
{
    private static readonly Dictionary<string, (string Description, string[] Notes)> Defaults = new()
    {
        ["mubtada"] = ("الجملة الاسمية تبدأ باسم مرفوع (المبتدأ) ونكمّل معناها بالخبر.",
            ["المبتدأ اسم مرفوع في أول الجملة الاسمية.", "الخبر مرفوع ويُتمّ معنى المبتدأ.", "مثال: العلمُ نورٌ."]),
        ["kana"] = ("تعرف على معنى كان وأخواتها وكيفية استخدامها في الجمل.",
            ["كان وأخواتها من الأفعال الناسخة.", "تدخل على الجملة الاسمية فترفع المبتدأ ويسمى اسمها، وتنصب الخبر ويسمى خبرها.",
             "أخواتها: أصبح، أضحى، أمسى، ظل، بات، صار، ليس."]),
        ["inna"] = ("إنّ وأخواتها حروف ناسخة تنصب المبتدأ وترفع الخبر.",
            ["إنّ وأخواتها حروف ناسخة.", "تنصب المبتدأ ويسمى اسمها، وترفع الخبر ويسمى خبرها.", "أخواتها: أنّ، كأنّ، لكنّ، ليت، لعلّ."]),
        ["fail"] = ("الفاعل اسم مرفوع يدل على من قام بالفعل، ونائب الفاعل يحل محله مع الفعل المبني للمجهول.",
            ["الفاعل اسم مرفوع يأتي بعد الفعل.", "نائب الفاعل يأتي بعد الفعل المبني للمجهول ويكون مرفوعًا.", "مثال: كتبَ الطالبُ الدرسَ / كُتِبَ الدرسُ."]),
        ["mafool"] = ("المفعول به اسم منصوب يدل على من وقع عليه الفعل.",
            ["المفعول به اسم منصوب.", "يقع عليه فعل الفاعل.", "مثال: قرأ الطالبُ الكتابَ."]),
        ["jar"] = ("حروف الجر تجرّ الاسم الذي بعدها.",
            ["الاسم بعد حرف الجر مجرور.", "من حروف الجر: من، إلى، عن، على، في، الباء، اللام.", "مثال: ذهبتُ إلى المدرسةِ."]),
        ["idafa"] = ("المضاف إليه اسم مجرور يأتي بعد اسم آخر ليوضحه.",
            ["المضاف إليه مجرور دائمًا.", "المضاف يُعرب حسب موقعه في الجملة.", "مثال: كتابُ الطالبِ جديدٌ."]),
        ["tawabi"] = ("النعت والتوكيد والبدل تتبع ما قبلها في الإعراب.",
            ["التابع يأخذ إعراب المتبوع.", "النعت يصف، والتوكيد يقوّي، والبدل يوضّح.", "مثال: جاء الطالبُ المجتهدُ نفسُه."]),
    };

    /// <summary>A lesson video for each default topic (YouTube, 26 Oct 2026); the admin can change it.</summary>
    private static readonly Dictionary<string, string> DefaultVideos = new()
    {
        ["mubtada"] = "https://www.youtube.com/watch?v=sc4OP-q0lwM",
        ["kana"] = "https://www.youtube.com/watch?v=aXe1iRaVUYY",
        ["inna"] = "https://www.youtube.com/watch?v=6exrOOT9chw",
        ["fail"] = "https://www.youtube.com/watch?v=eJdkJU42JrQ",
        ["mafool"] = "https://www.youtube.com/watch?v=-sSadKciHjA",
        ["jar"] = "https://www.youtube.com/watch?v=fTYiZ5yqweA",
        ["idafa"] = "https://www.youtube.com/watch?v=vFBGO9pF3Ew",
        ["tawabi"] = "https://www.youtube.com/watch?v=iRLcZX_zj9E",
    };

    /// <summary>A short vertical video for each default topic (YouTube Shorts, checked as embeddable on 26 Oct 2026).</summary>
    private static readonly Dictionary<string, string> DefaultShorts = new()
    {
        ["mubtada"] = "https://www.youtube.com/shorts/ku1aWZTqUuA",
        ["kana"] = "https://www.youtube.com/shorts/3FlV-TJbFmw",
        ["inna"] = "https://www.youtube.com/shorts/--RaHqUDWcM",
        ["fail"] = "https://www.youtube.com/shorts/jbbHGqXQzA8",
        ["mafool"] = "https://www.youtube.com/shorts/PtLlv5avm2I",
        ["jar"] = "https://www.youtube.com/shorts/IIFdCLuu0C0",
        ["idafa"] = "https://www.youtube.com/shorts/ACkQhW5awf8",
        ["tawabi"] = "https://www.youtube.com/shorts/GOxlzxVer_4",
    };

    /// <summary>Shorts given before and taken back (the TikTok of المبتدأ والخبر, removed on 26 Oct 2026): replaced by the default.</summary>
    private static readonly HashSet<string> RetiredShorts = ["https://www.tiktok.com/@mervatmahmoud3/video/7677361894063148309"];

    public static GrammarTopic Topic(GrammarTopicEntry e) => new(e.Key, e.TitleAr, e.TitleEn, e.RoleList());

    public static IReadOnlyList<string> Notes(GrammarTopicEntry e) => TeachingJson.Read<List<string>>(e.NotesJson);

    public static GrammarTopicDto Dto(GrammarTopicEntry e, string status, int right, int? quick) =>
        new(e.Key, e.TitleAr, e.TitleEn, status, right, quick, e.Order, e.DescriptionAr, e.VideoUrl, Notes(e), e.RoleList(), e.ShortVideoUrl);

    /// <summary>Every topic (the inactive too when asked), in the admin's order; adds the default topics on a new database.</summary>
    public static async Task<IReadOnlyList<GrammarTopicEntry>> LoadEntriesAsync(
        ITeachingAiRepository repo, DateTime now, CancellationToken ct, bool activeOnly = true)
    {
        var topics = await repo.GetTopicsAsync(ct);
        if (topics.Count == 0)
        {
            var order = 1;
            foreach (var t in GrammarTopics.All)
            {
                var (description, notes) = Defaults.GetValueOrDefault(t.Key, ("", []));
                repo.Add(new GrammarTopicEntry
                {
                    Key = t.Key, TitleAr = t.TitleAr, TitleEn = t.TitleEn, Roles = string.Join(",", t.Roles), Order = order++,
                    DescriptionAr = description, NotesJson = TeachingJson.Write(notes), UpdatedUtc = now,
                    VideoUrl = DefaultVideos.GetValueOrDefault(t.Key),
                    ShortVideoUrl = DefaultShorts.GetValueOrDefault(t.Key),
                });
            }
            await repo.SaveAsync(ct);
            topics = await repo.GetTopicsAsync(ct);
        }
        else if (topics.Any(t => GrammarTopics.OldRoles.GetValueOrDefault(t.Key) == t.Roles))
        {
            // Topics saved with the first role names take the Nahw Coach names (the admin's own edits are kept).
            foreach (var old in topics.Where(t => GrammarTopics.OldRoles.GetValueOrDefault(t.Key) == t.Roles))
                if (await repo.FindTopicAsync(old.Id, ct) is { } tracked && GrammarTopics.Find(old.Key) is { } fresh)
                {
                    tracked.Roles = string.Join(",", fresh.Roles);
                    tracked.UpdatedUtc = now;
                }
            await repo.SaveAsync(ct);
            topics = await repo.GetTopicsAsync(ct);
        }
        bool Bare(GrammarTopicEntry t) =>
            (t.VideoUrl is null && DefaultVideos.ContainsKey(t.Key))
            || ((t.ShortVideoUrl is null || RetiredShorts.Contains(t.ShortVideoUrl)) && DefaultShorts.ContainsKey(t.Key));
        if (topics.Any(Bare))
        {
            // Topics added before the videos get theirs; a video the admin set is kept.
            foreach (var bare in topics.Where(Bare))
                if (await repo.FindTopicAsync(bare.Id, ct) is { } tracked)
                {
                    tracked.VideoUrl ??= DefaultVideos.GetValueOrDefault(bare.Key);
                    if (tracked.ShortVideoUrl is null || RetiredShorts.Contains(tracked.ShortVideoUrl))
                        tracked.ShortVideoUrl = DefaultShorts.GetValueOrDefault(bare.Key);
                    tracked.UpdatedUtc = now;
                }
            await repo.SaveAsync(ct);
            topics = await repo.GetTopicsAsync(ct);
        }
        return topics.Where(t => !activeOnly || t.IsActive).OrderBy(t => t.Order).ThenBy(t => t.TitleAr).ToList();
    }

    public static async Task<IReadOnlyList<GrammarTopic>> LoadAsync(ITeachingAiRepository repo, DateTime now, CancellationToken ct) =>
        (await LoadEntriesAsync(repo, now, ct)).Select(Topic).ToList();

    public static async Task<GrammarTopic?> FindAsync(ITeachingAiRepository repo, string key, DateTime now, CancellationToken ct, bool activeOnly = true)
    {
        var k = (key ?? "").Trim().ToLowerInvariant();
        return (await LoadEntriesAsync(repo, now, ct, activeOnly)).FirstOrDefault(t => t.Key == k) is { } e ? Topic(e) : null;
    }
}

/// <summary>The words a teacher's correction changed, sentence by sentence and word by word.</summary>
public static class GrammarCorrections
{
    public static IEnumerable<GrammarCorrection> Diff(IReadOnlyList<ParsedSentence> before, IReadOnlyList<ParsedSentence> after)
    {
        for (var s = 0; s < Math.Min(before.Count, after.Count); s++)
        {
            var (old, now) = (before[s], after[s]);
            for (var w = 0; w < Math.Min(old.Words.Count, now.Words.Count); w++)
                if (!ArabicText.Same(old.Words[w].Role, now.Words[w].Role))
                    yield return new GrammarCorrection
                    {
                        Sentence = now.Text.Length > 400 ? now.Text[..400] : now.Text, Word = now.Words[w].Word,
                        AiRole = old.Words[w].Role, TeacherRole = now.Words[w].Role,
                    };
        }
    }
}

// ---------- Ask the coach (student) ----------

public sealed record AskTurnDto(string Role, string Text);

/// <param name="Context">The sentence or note the student is looking at, if any.</param>
/// <param name="History">The last turns of this chat (up to 10), so the coach can follow.</param>
public sealed record AskGrammarRequest(string? Question, string? Context, IReadOnlyList<AskTurnDto>? History);

public sealed record AskGrammarResultDto(string Answer);

/// <summary>POST student/grammar/topics/{key}/ask: "اسأل المساعد الذكي" next to the lesson.</summary>
public sealed class AskGrammarHandler(ITeachingAiRepository repo, ITeachingAiClient ai, TimeProvider clock)
{
    public async Task<Result<AskGrammarResultDto>> HandleAsync(string topicKey, AskGrammarRequest request, CancellationToken cancellationToken)
    {
        var question = request.Question?.Trim() ?? "";
        if (question.Length is 0 or > 600)
            return Error.Validation(new Dictionary<string, string[]> { ["question"] = ["Write your question (up to 600 characters)."] });
        var topic = await GrammarCatalog.FindAsync(repo, topicKey, clock.GetUtcNow().UtcDateTime, cancellationToken);
        if (topic is null) return GrammarErrors.TopicNotFound;

        var history = (request.History ?? []).Where(h => !string.IsNullOrWhiteSpace(h.Text)).TakeLast(10)
            .Select(h => new AskTurn(h.Role == "coach" ? "coach" : "student", h.Text.Length > 600 ? h.Text[..600] : h.Text)).ToList();
        var context = request.Context?.Trim() ?? "";
        var answer = await ai.AskAsync(topic.TitleAr, question, context.Length > 600 ? context[..600] : context, history, cancellationToken);
        if (!answer.Succeeded) return TeachingAiErrors.AiUnavailable;
        return new AskGrammarResultDto(answer.Value!);
    }
}

// ---------- Admin ----------

public sealed record AdminGrammarTopicDto(
    Guid Id, string Key, string TitleAr, string TitleEn, string? DescriptionAr, IReadOnlyList<string> Roles, string? VideoUrl,
    IReadOnlyList<string> Notes, int Order, bool IsActive, int Practicing, int Mastered, string? ShortVideoUrl = null);

public sealed record SaveGrammarTopicRequest(
    string? Key, string? TitleAr, string? TitleEn, string? DescriptionAr, IReadOnlyList<string>? Roles, string? VideoUrl,
    IReadOnlyList<string>? Notes, bool? IsActive, string? ShortVideoUrl = null);

public sealed record ReorderGrammarTopicsRequest(IReadOnlyList<Guid>? Ids);

public sealed record GrammarCorrectionDto(
    Guid Id, Guid PassageId, string PassageTitle, string TeacherName, string Sentence, string Word, string AiRole, string TeacherRole, DateTime CreatedUtc);

/// <param name="Count">Corrections where the AI gave <paramref name="AiRole"/> and the teacher changed it.</param>
public sealed record AiMistakeDto(string AiRole, string TeacherRole, int Count);

public sealed record GrammarCorrectionsReportDto(int Total, int Passages, int Teachers, IReadOnlyList<AiMistakeDto> TopMistakes, IReadOnlyList<GrammarCorrectionDto> Recent);

public static partial class GrammarAdmin
{
    [GeneratedRegex("^[a-z][a-z0-9-]{1,28}$")]
    public static partial Regex Key();

    public static Error? Validate(SaveGrammarTopicRequest r, bool creating)
    {
        Error Field(string f, string m) => Error.Validation(new Dictionary<string, string[]> { [f] = [m] });
        if (creating && (r.Key is null || !Key().IsMatch(r.Key.Trim().ToLowerInvariant()))) return Field("key", "Use 2 to 29 small English letters, digits and dashes.");
        if (creating || r.TitleAr is not null)
            if (string.IsNullOrWhiteSpace(r.TitleAr) || r.TitleAr.Trim().Length > 80) return Field("titleAr", "Write the Arabic title (up to 80 characters).");
        if (r.TitleEn is { Length: > 80 }) return Field("titleEn", "The English title is up to 80 characters.");
        if (r.DescriptionAr is { Length: > 300 }) return Field("descriptionAr", "The description is up to 300 characters.");
        if (creating || r.Roles is not null)
            if (r.Roles is null || r.Roles.Count(x => !string.IsNullOrWhiteSpace(x)) is < 2 or > 8 || r.Roles.Any(x => x.Length > 40))
                return Field("roles", "Add 2 to 8 roles (for example: اسم كان، خبر كان).");
        if (r.VideoUrl is { Length: > 0 } url && (url.Length > 500 || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http")))
            return Field("videoUrl", "Use a full video link (https://…).");
        if (r.ShortVideoUrl is { Length: > 0 } shortUrl && (shortUrl.Length > 500 || !Uri.TryCreate(shortUrl.Trim(), UriKind.Absolute, out var s) || s.Scheme is not ("https" or "http")))
            return Field("shortVideoUrl", "Use a full video link (https://…).");
        if (r.Notes is { } notes && (notes.Count > 6 || notes.Any(n => n.Length > 200))) return Field("notes", "Up to 6 notes of up to 200 characters.");
        return null;
    }

    public static void Apply(GrammarTopicEntry e, SaveGrammarTopicRequest r, DateTime now)
    {
        if (r.TitleAr is not null) e.TitleAr = r.TitleAr.Trim();
        if (r.TitleEn is not null) e.TitleEn = r.TitleEn.Trim();
        if (r.DescriptionAr is not null) e.DescriptionAr = string.IsNullOrWhiteSpace(r.DescriptionAr) ? null : r.DescriptionAr.Trim();
        if (r.Roles is not null) e.Roles = string.Join(",", r.Roles.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim().Replace(",", "،")));
        if (r.VideoUrl is not null) e.VideoUrl = string.IsNullOrWhiteSpace(r.VideoUrl) ? null : r.VideoUrl.Trim();
        if (r.ShortVideoUrl is not null) e.ShortVideoUrl = string.IsNullOrWhiteSpace(r.ShortVideoUrl) ? null : r.ShortVideoUrl.Trim();
        if (r.Notes is not null) e.NotesJson = TeachingJson.Write(r.Notes.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()).ToList());
        if (r.IsActive is { } active) e.IsActive = active;
        e.UpdatedUtc = now;
    }

    public static async Task<List<AdminGrammarTopicDto>> ListAsync(ITeachingAiRepository repo, DateTime now, CancellationToken ct)
    {
        var topics = await GrammarCatalog.LoadEntriesAsync(repo, now, ct, activeOnly: false);
        var counts = await repo.CountProgressByTopicAsync(ct);
        return topics.Select(t => Dto(t, counts)).ToList();
    }

    public static AdminGrammarTopicDto Dto(GrammarTopicEntry t, IReadOnlyDictionary<(string Key, string Status), int> counts) =>
        new(t.Id, t.Key, t.TitleAr, t.TitleEn, t.DescriptionAr, t.RoleList(), t.VideoUrl, GrammarCatalog.Notes(t), t.Order, t.IsActive,
            counts.GetValueOrDefault((t.Key, GrammarStatus.Practicing)), counts.GetValueOrDefault((t.Key, GrammarStatus.Mastered)), t.ShortVideoUrl);

    public static readonly Error TopicExists = new("TOPIC_EXISTS", "A topic with this key already exists.", ErrorType.Conflict);
}

public sealed class GetAdminGrammarTopicsHandler(ITeachingAiRepository repo, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<AdminGrammarTopicDto>>> HandleAsync(CancellationToken cancellationToken) =>
        await GrammarAdmin.ListAsync(repo, clock.GetUtcNow().UtcDateTime, cancellationToken);
}

/// <summary>POST admin/grammar/topics: a new topic at the end of the list.</summary>
public sealed class CreateGrammarTopicHandler(ITeachingAiRepository repo, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<AdminGrammarTopicDto>>> HandleAsync(SaveGrammarTopicRequest request, CancellationToken cancellationToken)
    {
        if (GrammarAdmin.Validate(request, creating: true) is { } error) return error;
        var now = clock.GetUtcNow().UtcDateTime;
        var topics = await GrammarCatalog.LoadEntriesAsync(repo, now, cancellationToken, activeOnly: false);
        var key = request.Key!.Trim().ToLowerInvariant();
        if (topics.Any(t => t.Key == key)) return GrammarAdmin.TopicExists;
        var entry = new GrammarTopicEntry { Key = key, TitleEn = "", Order = topics.Count == 0 ? 1 : topics.Max(t => t.Order) + 1 };
        GrammarAdmin.Apply(entry, request with { IsActive = request.IsActive ?? true }, now);
        repo.Add(entry);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GrammarAdmin.ListAsync(repo, now, cancellationToken);
    }
}

/// <summary>PUT admin/grammar/topics/{id}: title, roles, video, notes, or hiding it (IsActive false keeps the students' progress).</summary>
public sealed class UpdateGrammarTopicHandler(ITeachingAiRepository repo, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<AdminGrammarTopicDto>>> HandleAsync(Guid id, SaveGrammarTopicRequest request, CancellationToken cancellationToken)
    {
        if (GrammarAdmin.Validate(request, creating: false) is { } error) return error;
        var now = clock.GetUtcNow().UtcDateTime;
        await GrammarCatalog.LoadEntriesAsync(repo, now, cancellationToken, activeOnly: false);
        var entry = await repo.FindTopicAsync(id, cancellationToken);
        if (entry is null) return GrammarErrors.TopicNotFound;
        GrammarAdmin.Apply(entry, request, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GrammarAdmin.ListAsync(repo, now, cancellationToken);
    }
}

/// <summary>PUT admin/grammar/topics/order: the topics in the new order (every id once).</summary>
public sealed class ReorderGrammarTopicsHandler(ITeachingAiRepository repo, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<AdminGrammarTopicDto>>> HandleAsync(ReorderGrammarTopicsRequest request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var topics = await GrammarCatalog.LoadEntriesAsync(repo, now, cancellationToken, activeOnly: false);
        var ids = request.Ids ?? [];
        if (ids.Count != topics.Count || ids.Distinct().Count() != ids.Count || ids.Any(id => topics.All(t => t.Id != id)))
            return Error.Validation(new Dictionary<string, string[]> { ["ids"] = ["Send every topic once, in the new order."] });
        for (var i = 0; i < ids.Count; i++)
        {
            var entry = await repo.FindTopicAsync(ids[i], cancellationToken);
            entry!.Order = i + 1;
            entry.UpdatedUtc = now;
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GrammarAdmin.ListAsync(repo, now, cancellationToken);
    }
}

/// <summary>GET admin/grammar/corrections (US-14): what teachers changed in the AI's parsing, and the AI's most common mistakes.</summary>
public sealed class GetGrammarCorrectionsHandler(ITeachingAiRepository repo)
{
    public async Task<Result<GrammarCorrectionsReportDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var all = await repo.GetCorrectionsAsync(cancellationToken);
        var names = await repo.GetUserNamesAsync(all.Select(c => c.TeacherId).Distinct().ToList(), cancellationToken);
        var titles = await repo.GetPassageTitlesAsync(all.Select(c => c.PassageId).Distinct().ToList(), cancellationToken);
        var top = all.GroupBy(c => (Ai: ArabicText.Normalize(c.AiRole), Teacher: ArabicText.Normalize(c.TeacherRole)))
            .Select(g => new AiMistakeDto(g.First().AiRole, g.First().TeacherRole, g.Count()))
            .OrderByDescending(m => m.Count).Take(8).ToList();
        var recent = all.OrderByDescending(c => c.CreatedUtc).Take(50).Select(c => new GrammarCorrectionDto(c.Id, c.PassageId,
            titles.GetValueOrDefault(c.PassageId) ?? "", names.GetValueOrDefault(c.TeacherId) ?? "", c.Sentence, c.Word, c.AiRole, c.TeacherRole, c.CreatedUtc)).ToList();
        return new GrammarCorrectionsReportDto(all.Count, all.Select(c => c.PassageId).Distinct().Count(), all.Select(c => c.TeacherId).Distinct().Count(), top, recent);
    }
}
