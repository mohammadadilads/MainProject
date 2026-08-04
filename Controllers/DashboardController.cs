using IncidentRegistrationMvc.Business;
using IncidentRegistrationMvc.Models;
using IncidentRegistrationMvc.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IncidentRegistrationMvc.Controllers;

public class DashboardController : Controller
{
    private readonly IApplicationService _service;
    private readonly IAccessRightScopeService _accessScope;
    private readonly INotificationSender _notifications;
    private readonly IDataProtector _reportLinkProtector;
    public DashboardController(IApplicationService service, IAccessRightScopeService accessScope, INotificationSender notifications, IDataProtectionProvider dataProtectionProvider)
    {
        _service = service;
        _accessScope = accessScope;
        _notifications = notifications;
        _reportLinkProtector = dataProtectionProvider.CreateProtector("IncidentRegistrationMvc.PublicReportLink.v1");
    }

    [HttpGet]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> PublicReport(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return NotFound();

        try
        {
            string[] values = _reportLinkProtector.Unprotect(token).Split(':');
            if (values.Length != 2 || !int.TryParse(values[0], out int reportId) ||
                !int.TryParse(values[1], out int clientId))
                return NotFound();

            FormResponse? report = await _service.FindReportForPublicLinkAsync<FormResponse>(reportId, clientId);
            return report == null ? NotFound() : View(report);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return NotFound();
        }
    }

    public async Task<IActionResult> Index()
    {
        var data = await GetVisibleResponsesAsync();
        if (data == null)
            return RedirectToAction("Login", "Account");

        ViewBag.IsAdmin = IsAdmin();
        ViewBag.IsSuperAdmin = IsSuperAdmin();
        IQueryable<LocationMachineMaster> machineQuery = _service.Query<LocationMachineMaster>();
        if (!IsSuperAdmin()) machineQuery = await _accessScope.ScopeMachinesAsync(machineQuery);
        List<LocationMachineMaster> machines = IsAdmin() ? await machineQuery.ToListAsync() : [];
        return View(new DashboardViewModel
        {
            Reports = data,
            TotalMachines = machines.Count,
            NewMachines = machines.Count(x => x.AgeClassification == "New Machine"),
            OldMachines = machines.Count(x => x.AgeClassification == "Old Machine"),
            ActiveMachines = machines.Count(x => x.LifecycleStatus == "Active"),
            UnderMaintenanceMachines = machines.Count(x => x.LifecycleStatus == "Under Maintenance"),
            EndOfLifeMachines = machines.Count(x => LocationMachineMaster.EndOfLifeStatuses.Contains(x.LifecycleStatus)),
            OpenReports = data.Count(x => !IsCompletedStatus(x.ResolvedStatus)),
            CompletedReports = data.Count(x => IsCompletedStatus(x.ResolvedStatus))
        });
    }

    public async Task<IActionResult> Reports()
    {
        var data = await GetVisibleResponsesAsync();
        if (data == null)
            return RedirectToAction("Login", "Account");

        SetReportData(data);
        var unrepairedMachines = data
            .Where(x => !IsCompletedStatus(x.ResolvedStatus))
            .GroupBy(x => x.EchoMachine ?? x.Device)
            .OrderByDescending(x => x.Count())
            .ToList();
        ViewBag.UnrepairedMachineLabels = unrepairedMachines.Select(x => x.Key).ToArray();
        ViewBag.UnrepairedMachineCounts = unrepairedMachines.Select(x => x.Count()).ToArray();

        IQueryable<LocationMachineMaster> machineQuery = _service.Query<LocationMachineMaster>()
            .Where(x => x.IsActive);
        if (!IsSuperAdmin())
            machineQuery = await _accessScope.ScopeMachinesAsync(machineQuery);

        DateTime today = DateTime.Today;
        DateTime expiryLimit = today.AddDays(30);
        List<LocationMachineMaster> expiringMachines = await machineQuery.Where(x =>
            x.AnnualPreventiveDueDate.HasValue &&
            x.AnnualPreventiveDueDate.Value <= expiryLimit)
            .OrderBy(x => x.AnnualPreventiveDueDate)
            .ToListAsync();
        ViewBag.ExpiringMachineLabels = expiringMachines.Select(x => x.EchoMachine).ToArray();
        ViewBag.ExpiringMachineDays = expiringMachines
            .Select(x => (x.AnnualPreventiveDueDate!.Value.Date - today).Days)
            .ToArray();
        return View();
    }

    private void SetReportData(List<Models.FormResponse> data)
    {
        ViewBag.PriorityLabels = data.GroupBy(x => x.Priority).Select(g => g.Key).ToArray();
        ViewBag.PriorityCounts = data.GroupBy(x => x.Priority).Select(g => g.Count()).ToArray();
        ViewBag.StatusLabels = data.GroupBy(x => x.ResolvedStatus).Select(g => g.Key).ToArray();
        ViewBag.StatusCounts = data.GroupBy(x => x.ResolvedStatus).Select(g => g.Count()).ToArray();
        ViewBag.MachineLabels = data.GroupBy(x => x.EchoMachine ?? x.Device).OrderByDescending(g => g.Count()).Take(10).Select(g => g.Key).ToArray();
        ViewBag.MachineCounts = data.GroupBy(x => x.EchoMachine ?? x.Device).OrderByDescending(g => g.Count()).Take(10).Select(g => g.Count()).ToArray();
        ViewBag.DepartmentLabels = data.GroupBy(x => x.Device).OrderByDescending(g => g.Count()).Select(g => g.Key).ToArray();
        ViewBag.DepartmentCounts = data.GroupBy(x => x.Device).OrderByDescending(g => g.Count()).Select(g => g.Count()).ToArray();
        ViewBag.StaffLabels = data.GroupBy(x => x.ReportedByUser?.Username ?? x.ReporterName).OrderByDescending(g => g.Count()).Take(10).Select(g => g.Key).ToArray();
        ViewBag.StaffCounts = data.GroupBy(x => x.ReportedByUser?.Username ?? x.ReporterName).OrderByDescending(g => g.Count()).Take(10).Select(g => g.Count()).ToArray();
        DateTime monthStart = new(DateTime.Today.Year, DateTime.Today.Month, 1);
        var months = Enumerable.Range(0, 12).Select(i => monthStart.AddMonths(i - 11)).ToList();
        ViewBag.MonthLabels = months.Select(x => x.ToString("MMM yyyy")).ToArray();
        ViewBag.MonthCounts = months.Select(x => data.Count(r => r.CreatedOn.Year == x.Year && r.CreatedOn.Month == x.Month)).ToArray();
    }

    private async Task<List<Models.FormResponse>?> GetVisibleResponsesAsync()
    {
        if (HttpContext.Session.GetString("IsLoggedIn") != "true")
            return null;

        if (!await IsActiveLoggedInUserAsync())
        {
            HttpContext.Session.Clear();
            return null;
        }

        int? userId = HttpContext.Session.GetInt32("UserId");
        // Both the dashboard table and the Reports charts use this query.
        // Keep the soft-delete condition explicit here so hidden reports can
        // never contribute to either panel or its analytics.
        var query = _service.Query<FormResponse>()
            .Where(x => !x.IsDeleted);
        if (IsAdmin() && !IsSuperAdmin())
            query = await _accessScope.ScopeResponsesAsync(query);
        else if (!IsAdmin())
            query = query.Where(x => x.ReportedBy == userId);

        return await query.OrderByDescending(x => x.Id).ToListAsync();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, string status)
    {
        if (HttpContext.Session.GetString("IsLoggedIn") != "true")
            return RedirectToAction("Login", "Account");

        if (!await IsActiveLoggedInUserAsync())
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login", "Account");
        }

        if (!IsAdmin())
            return RedirectToAction("Create", "Registration");

        string[] allowedStatuses = ["New", "In Progress", "Completed", "Closed"];
        if (!allowedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
            return BadRequest("Invalid report status.");

        IQueryable<FormResponse> query = _service.Query<FormResponse>()
            .Where(x => x.Id == id && !x.IsDeleted);
        if (!IsSuperAdmin())
            query = await _accessScope.ScopeResponsesAsync(query);

        var item = await query.FirstOrDefaultAsync();
        if (item != null)
        {
            string oldStatus = item.ResolvedStatus;
            item.ResolvedStatus = status;
            item.ResolvedOn = IsCompletedStatus(status)
                ? DateTime.Now
                : null;
            if (item.ReportedBy.HasValue)
            {
                _service.Add(new UserNotification
                {
                    UserId = item.ReportedBy.Value,
                    Title = $"Report #{item.ResponseId} updated",
                    Message = $"Status changed from {oldStatus} to {status}.",
                    Url = Url.Action(nameof(Index), "Dashboard") + $"#report-{item.Id}"
                });
            }
            await _service.SaveChangesAsync();
            List<string> recipients = await _service.Query<User>()
                .Where(x => x.IsActive && (x.UserId == item.ReportedBy ||
                    x.UserType == SystemRoles.SuperAdmin || x.UserType == SystemRoles.SystemOwner))
                .Select(x => x.Email).ToListAsync();
            string token = _reportLinkProtector.Protect($"{item.Id}:{item.ClientId}");
            string reportUrl = Url.Action(nameof(PublicReport), "Dashboard", new { token }, Request.Scheme, Request.Host.ToString())!;
            await _notifications.SendReportStatusChangedAsync(item, oldStatus, recipients, reportUrl);
        }
        return RedirectToAction("Index");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HideReport(int id)
    {
        if (HttpContext.Session.GetString("IsLoggedIn") != "true")
            return RedirectToAction("Login", "Account");

        if (!await IsActiveLoggedInUserAsync())
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login", "Account");
        }

        if (!IsSuperAdmin())
            return Forbid();

        var item = await _service.FindAsync<FormResponse>(id);
        if (item == null)
            return NotFound();

        item.IsDeleted = true;
        await _service.SaveChangesAsync();

        TempData["Success"] = $"Report #{item.ResponseId} was removed from the admin and user panels. Its history was retained.";
        return RedirectToAction(nameof(Index));
    }

    private bool IsAdmin()
    {
        return SystemRoles.IsAdministrator(HttpContext.Session.GetString("UserType"));
    }

    private static bool IsCompletedStatus(string status) =>
        status.Equals("Completed", StringComparison.OrdinalIgnoreCase) ||
        status.Equals("Closed", StringComparison.OrdinalIgnoreCase) ||
        status.Equals("Resolved", StringComparison.OrdinalIgnoreCase);

    private bool IsSuperAdmin()
    {
        return SystemRoles.IsSuperAdminOrOwner(HttpContext.Session.GetString("UserType"));
    }

    private async Task<bool> IsActiveLoggedInUserAsync()
    {
        int? userId = HttpContext.Session.GetInt32("UserId");
        return userId.HasValue && await _service.Query<User>().AnyAsync(x => x.UserId == userId && x.IsActive);
    }
}
