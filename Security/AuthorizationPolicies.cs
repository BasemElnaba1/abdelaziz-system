namespace HossamFullAuth.Security;

public static class AuthorizationPolicies
{
    public const string AdministratorsOnly = "AdministratorsOnly";
    public const string AdministratorsAndEmployees = "AdministratorsAndEmployees";
    public const string AnyApplicationUser = "AnyApplicationUser";
    public const string OwnersOnly = "OwnersOnly";
}
