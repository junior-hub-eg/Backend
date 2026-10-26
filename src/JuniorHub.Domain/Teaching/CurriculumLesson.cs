using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Teaching;

/// <summary>
/// A lesson inside a curriculum unit (T4-T5, 24 Oct 2026).
/// </summary>
public sealed class CurriculumLesson : Entity
{
    private CurriculumLesson() { }

    public CurriculumLesson(
        Guid unitId,
        string titleAr,
        string titleEn,
        string? summaryAr,
        string? summaryEn,
        int orderIndex,
        string status,
        DateTime createdUtc)
    {
        UnitId = unitId;
        TitleAr = titleAr.Trim();
        TitleEn = titleEn.Trim();
        SummaryAr = summaryAr?.Trim();
        SummaryEn = summaryEn?.Trim();
        OrderIndex = orderIndex;
        Status = status.Trim();
        CreatedUtc = createdUtc;
    }

    public Guid UnitId { get; private set; }
    public string TitleAr { get; private set; } = "";
    public string TitleEn { get; private set; } = "";
    public string? SummaryAr { get; private set; }
    public string? SummaryEn { get; private set; }
    public int OrderIndex { get; private set; }
    public string Status { get; private set; } = "Published";
    public DateTime CreatedUtc { get; private set; }

    /// <summary>The lesson's explanation video (a YouTube link or a video file), shown above its activities (26 Oct 2026).</summary>
    public string? VideoUrl { get; private set; }

    public void SetVideo(string? videoUrl) => VideoUrl = string.IsNullOrWhiteSpace(videoUrl) ? null : videoUrl.Trim();

    /// <summary>A short vertical video of the lesson (a YouTube Short or a TikTok), shown next to the lesson video.</summary>
    public string? ShortVideoUrl { get; private set; }

    public void SetShortVideo(string? url) => ShortVideoUrl = string.IsNullOrWhiteSpace(url) ? null : url.Trim();

    public void Update(string titleAr, string titleEn, string? summaryAr, string? summaryEn, int orderIndex, string status)
    {
        TitleAr = titleAr.Trim();
        TitleEn = titleEn.Trim();
        SummaryAr = summaryAr?.Trim();
        SummaryEn = summaryEn?.Trim();
        OrderIndex = orderIndex;
        Status = status.Trim();
    }
}
