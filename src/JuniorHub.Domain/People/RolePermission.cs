using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.People;

/// <summary>
/// Permission row specifying View/Edit/Delete access for an area (e.g. Student Management, Squads, Mentors, System Settings).
/// </summary>
public sealed class RolePermission : Entity
{
    private RolePermission() { }

    public RolePermission(Guid roleId, string area, bool canView, bool canEdit, bool canDelete)
    {
        RoleId = roleId;
        Area = area.Trim();
        CanView = canView;
        CanEdit = canEdit;
        CanDelete = canDelete;
    }

    public Guid RoleId { get; private set; }
    public string Area { get; private set; } = "";
    public bool CanView { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }

    public void Update(bool canView, bool canEdit, bool canDelete)
    {
        CanView = canView;
        CanEdit = canEdit;
        CanDelete = canDelete;
    }
}
