using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Teaching;

/// <summary>
/// A practice problem inside a curriculum lesson (T4-T5, 24 Oct 2026).
/// Contains question statement, steps, accepted answers, hints, and simulation params.
/// </summary>
public sealed class CurriculumProblem : Entity
{
    private CurriculumProblem() { }

    public CurriculumProblem(
        Guid lessonId,
        string titleAr,
        string titleEn,
        string statementAr,
        string statementEn,
        string difficulty,
        string topic,
        string stepsJson,
        string answer,
        string acceptedFormatsJson,
        string hintsJson,
        string? simulationType,
        string? simulationParamsJson,
        int orderIndex,
        DateTime createdUtc)
    {
        LessonId = lessonId;
        TitleAr = titleAr.Trim();
        TitleEn = titleEn.Trim();
        StatementAr = statementAr.Trim();
        StatementEn = statementEn.Trim();
        Difficulty = difficulty.Trim();
        Topic = topic.Trim();
        StepsJson = stepsJson.Trim();
        Answer = answer.Trim();
        AcceptedFormatsJson = acceptedFormatsJson.Trim();
        HintsJson = hintsJson.Trim();
        SimulationType = simulationType?.Trim();
        SimulationParamsJson = simulationParamsJson?.Trim();
        OrderIndex = orderIndex;
        CreatedUtc = createdUtc;
    }

    public Guid LessonId { get; private set; }
    public string TitleAr { get; private set; } = "";
    public string TitleEn { get; private set; } = "";
    public string StatementAr { get; private set; } = "";
    public string StatementEn { get; private set; } = "";
    public string Difficulty { get; private set; } = "Beginner";
    public string Topic { get; private set; } = "";
    public string StepsJson { get; private set; } = "[]";
    public string Answer { get; private set; } = "";
    public string AcceptedFormatsJson { get; private set; } = "[]";
    public string HintsJson { get; private set; } = "[]";
    public string? SimulationType { get; private set; }
    public string? SimulationParamsJson { get; private set; }
    public int OrderIndex { get; private set; }
    public DateTime CreatedUtc { get; private set; }

    public void Update(
        string titleAr,
        string titleEn,
        string statementAr,
        string statementEn,
        string difficulty,
        string topic,
        string stepsJson,
        string answer,
        string acceptedFormatsJson,
        string hintsJson,
        string? simulationType,
        string? simulationParamsJson,
        int orderIndex)
    {
        TitleAr = titleAr.Trim();
        TitleEn = titleEn.Trim();
        StatementAr = statementAr.Trim();
        StatementEn = statementEn.Trim();
        Difficulty = difficulty.Trim();
        Topic = topic.Trim();
        StepsJson = stepsJson.Trim();
        Answer = answer.Trim();
        AcceptedFormatsJson = acceptedFormatsJson.Trim();
        HintsJson = hintsJson.Trim();
        SimulationType = simulationType?.Trim();
        SimulationParamsJson = simulationParamsJson?.Trim();
        OrderIndex = orderIndex;
    }
}
