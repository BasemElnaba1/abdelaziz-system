namespace HossamFullAuth.Security;

public static class RoleName
{
    public const string All = ApplicationRoles.Admin + ", " + ApplicationRoles.Employee + ", " + ApplicationRoles.User;

    public const string Admin = ApplicationRoles.Admin;
}
