using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.People;

/// <summary>
/// What a role may do in one admin module (e.g. Student Management, Squads, Certificates): View, Create, Edit, Delete,
/// Approve and Export. The admin endpoints check it (26 Oct 2026).
/// </summary>
public sealed class RolePermission : Entity
{
    private RolePermission() { }

    public RolePermission(Guid roleId, string area, bool canView, bool canEdit, bool canDelete,
        bool canCreate = false, bool canApprove = false, bool canExport = false)
    {
        RoleId = roleId;
        Area = area.Trim();
        Update(canView, canEdit, canDelete, canCreate, canApprove, canExport);
    }

    public Guid RoleId { get; private set; }
    public string Area { get; private set; } = "";
    public bool CanView { get; set; }
    public bool CanCreate { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanApprove { get; set; }
    public bool CanExport { get; set; }

    public void Update(bool canView, bool canEdit, bool canDelete, bool canCreate = false, bool canApprove = false, bool canExport = false)
    {
        CanView = canView;
        CanCreate = canCreate;
        CanEdit = canEdit;
        CanDelete = canDelete;
        CanApprove = canApprove;
        CanExport = canExport;
    }
}
