using IncidentRegistrationMvc.Business;
using IncidentRegistrationMvc.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using IncidentRegistrationMvc.Services;

namespace IncidentRegistrationMvc.Controllers;

public class ActivityLogsController : Controller
{
    private readonly IApplicationService _service;
    private readonly IAccessRightScopeService _accessScope;

    public ActivityLogsController(IApplicationService service, IAccessRightScopeService accessScope)
    {
        _service = service;
        _accessScope = accessScope;
    }

    public async Task<IActionResult> Users()
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        List<UserActivityLog> logs;
        try
        {
            IQueryable<User> visibleUsers = await _accessScope.ScopeUsersAsync(_service.Query<User>());
            IQueryable<int> visibleUserIds = visibleUsers.Select(x => x.UserId);
            logs = await _service.Query<UserActivityLog>()
                .Where(x => visibleUserIds.Contains(x.UserId))
                .OrderByDescending(x => x.ActivityOn)
                .Take(300)
                .ToListAsync();
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            logs = [];
            ViewBag.Error = "User activity log table has not been created yet.";
        }

        return View(logs);
    }

    public async Task<IActionResult> AccessRights()
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        List<UserAccessRightMappingLog> logs;
        try
        {
            IQueryable<UserAccessRightMappingLog> query = _service.Query<UserAccessRightMappingLog>();
            if (!_accessScope.IsSuperAdmin)
            {
                List<int> accessRightIds = await _accessScope.GetAssignedIdsAsync();
                query = query.Where(x => accessRightIds.Contains(x.UserAccessRightId));
            }
            logs = await query
                .OrderByDescending(x => x.ActivityOn)
                .Take(300)
                .ToListAsync();
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            logs = [];
            ViewBag.Error = "Access-right activity log table has not been created yet.";
        }

        return View(logs);
    }

    public async Task<IActionResult> Audit()
    {
        IActionResult? authResult = await EnsureSuperAdminAsync();
        if (authResult != null) return authResult;
        return View(await _service.Query<AuditLog>().OrderByDescending(x => x.CreatedOn).Take(500).ToListAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAudit(long id)
    {
        IActionResult? authResult = await EnsureSuperAdminAsync();
        if (authResult != null) return authResult;

        AuditLog? log = await _service.Query<AuditLog>().FirstOrDefaultAsync(x => x.Id == id);
        if (log == null)
            return NotFound();

        log.IsDeleted = true;
        await _service.SaveChangesAsync();
        TempData["Success"] = "The audit activity was deleted. Its database record was retained.";
        return RedirectToAction(nameof(Audit));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSelectedAudit(List<long>? selectedIds)
    {
        IActionResult? authResult = await EnsureSuperAdminAsync();
        if (authResult != null) return authResult;

        // Audit() displays at most 500 rows. Keep the POST to that same bound so
        // a forged request cannot create an oversized SQL IN clause.
        long[] ids = selectedIds?.Where(x => x > 0).Distinct().Take(500).ToArray() ?? [];
        if (ids.Length == 0)
        {
            TempData["Error"] = "Select at least one audit activity to delete.";
            return RedirectToAction(nameof(Audit));
        }

        List<AuditLog> logs = await _service.Query<AuditLog>()
            .Where(x => ids.Contains(x.Id))
            .ToListAsync();

        foreach (AuditLog log in logs)
            log.IsDeleted = true;

        if (logs.Count > 0)
            await _service.SaveChangesAsync();

        TempData["Success"] = $"{logs.Count} audit {(logs.Count == 1 ? "activity was" : "activities were")} deleted.";
        return RedirectToAction(nameof(Audit));
    }

    private async Task<IActionResult?> EnsureAdminAsync()
    {
        if (HttpContext.Session.GetString("IsLoggedIn") != "true")
            return RedirectToAction("Login", "Account");

        int? userId = HttpContext.Session.GetInt32("UserId");
        bool activeUser = userId.HasValue && await _service.Query<User>().AnyAsync(x => x.UserId == userId && x.IsActive);
        if (!activeUser)
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login", "Account");
        }

        if (!SystemRoles.IsAdministrator(HttpContext.Session.GetString("UserType")))
            return RedirectToAction("Create", "Registration");

        return null;
    }

    private async Task<IActionResult?> EnsureSuperAdminAsync()
    {
        IActionResult? result = await EnsureAdminAsync();
        if (result != null) return result;
        return SystemRoles.IsSystemOwner(HttpContext.Session.GetString("UserType")) ? null : Forbid();
    }
}
