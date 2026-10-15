namespace JuniorHub.Application.Common;

public static class Names
{
    /// <summary>The first word of a full name, used to greet the student.</summary>
    public static string FirstName(string fullName) =>
        fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? fullName;
}
