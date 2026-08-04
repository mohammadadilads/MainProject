using IncidentRegistrationMvc.Models;

namespace IncidentRegistrationMvc.Services;

public sealed record RoleMenuItem(
    string Section,
    string Title,
    string Controller,
    string Action);

public interface IRoleMenuService
{
    IReadOnlyList<RoleMenuItem> GetMenu(string? role, bool isLoggedIn);
}

public sealed class RoleMenuService : IRoleMenuService
{
    private static readonly RoleMenuItem Registration = new("Operations", "Registration", "Registration", "Create");
    private static readonly RoleMenuItem Dashboard = new("Operations", "Dashboard", "Dashboard", "Index");
    private static readonly RoleMenuItem Reports = new("Operations", "Reports", "Dashboard", "Reports");
    private static readonly RoleMenuItem Messages = new("Operations", "Messages", "Communications", "Index");
    private static readonly RoleMenuItem ClientConfiguration = new("Administration", "Client Configuration", "ConfigureClients", "Index");
    private static readonly RoleMenuItem Users = new("Administration", "Users", "Users", "Index");
    private static readonly RoleMenuItem MachineMaster = new("Administration", "Machine Master", "LocationMachineMasters", "Index");
    private static readonly RoleMenuItem EmailLogs = new("Administration", "Email Logs", "EmailDeliveryLogs", "Index");
    private static readonly RoleMenuItem EmailDomains = new("System", "Email Domains", "ApprovedEmailDomains", "Index");
    private static readonly RoleMenuItem UserActivity = new("Activity", "User Activity", "ActivityLogs", "Users");
    private static readonly RoleMenuItem AccessRightActivity = new("Activity", "Access Rights Activity", "ActivityLogs", "AccessRights");
    private static readonly RoleMenuItem AllActivity = new("Activity", "All Activity", "ActivityLogs", "Audit");

    public IReadOnlyList<RoleMenuItem> GetMenu(string? role, bool isLoggedIn)
    {
        if (!isLoggedIn)
            return [];

        if (SystemRoles.IsSystemOwner(role))
            return [ Dashboard, Reports, Messages, ClientConfiguration, Users, MachineMaster,
                EmailDomains, UserActivity, AllActivity];//EmailLogs, AccessRightActivity,Registration

        if (string.Equals(role, SystemRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase))
            return [Dashboard, Reports, Messages, Users, MachineMaster, UserActivity];//AccessRightActivity

        if (string.Equals(role, SystemRoles.Admin, StringComparison.OrdinalIgnoreCase))
            return [Dashboard, Reports, Messages, Users, MachineMaster, UserActivity];//AccessRightActivity

        return [Dashboard,Registration,  Reports, Messages];
    }
}
