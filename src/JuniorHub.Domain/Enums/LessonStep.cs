namespace JuniorHub.Domain.Enums;

/// <summary>Steps of a lesson, in order. SchoolLink exists only for linked lessons (BR-09).</summary>
public enum LessonStep
{
    SchoolLink,
    Video,
    TryIt,
    Quiz,
    Done
}
