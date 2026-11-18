namespace HossamFullAuth.Security;

public static class RoleName
{
    // Legacy name retained to avoid a broad authorization rewrite in Phase 1.
    // Operational modules are internal staff-only; self-service User accounts are excluded.
    public const string All = ApplicationRoles.Admin + ", " + ApplicationRoles.Employee;

    public const string Admin = ApplicationRoles.Admin;
}
