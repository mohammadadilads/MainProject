namespace IncidentRegistrationMvc.Models;

public static class SystemRoles
{
    public const string SystemOwner = "SystemOwner";
    public const string SuperAdmin = "SuperAdmin";
    public const string Admin = "Admin";
    public const string User = "User";

    public static bool IsSystemOwner(string? role) =>
        string.Equals(role, SystemOwner, StringComparison.OrdinalIgnoreCase);

    public static bool IsSuperAdminOrOwner(string? role) =>
        IsSystemOwner(role) || string.Equals(role, SuperAdmin, StringComparison.OrdinalIgnoreCase);

    public static bool IsAdministrator(string? role) =>
        IsSuperAdminOrOwner(role) || string.Equals(role, Admin, StringComparison.OrdinalIgnoreCase);

    public static string DisplayName(string? role) => role switch
    {
        SystemOwner => "System Owner",
        SuperAdmin => "Super Admin",
        Admin => "Admin",
        _ => "User"
    };
}
