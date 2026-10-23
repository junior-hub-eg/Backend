namespace JuniorHub.Application.Abstractions;

/// <summary>The signed-in admin (23 Oct 2026).</summary>
public interface ICurrentAdmin
{
    Guid Id { get; }
}

/// <summary>
/// The owner is the admin from the server settings (Seed:Admin:Email). Only the owner adds other admins, from the
/// admin pages (23 Oct 2026); the admins it adds run the pages but cannot add admins.
/// </summary>
public interface IAdminOwner
{
    bool IsOwner(string email);
}
