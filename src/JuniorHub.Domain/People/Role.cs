using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.People;

/// <summary>
/// A customizable role with granular permissions per area for the admin Roles & Permissions screen (24 Oct 2026).
/// Default roles: "System Admin", "Content Manager", "Instructor / Mentor".
/// </summary>
public sealed class Role : Entity
{
    private Role() { }

    public Role(string name, string description, bool isSystemRole, DateTime createdUtc)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name is required.", nameof(name));
        Name = name.Trim();
        Description = description.Trim();
        IsSystemRole = isSystemRole;
        CreatedUtc = createdUtc;
    }

    public string Name { get; private set; } = "";
    public string Description { get; private set; } = "";
    public bool IsSystemRole { get; private set; }
    public DateTime CreatedUtc { get; private set; }

    public void Update(string name, string description)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name is required.", nameof(name));
        Name = name.Trim();
        Description = description.Trim();
    }
}
