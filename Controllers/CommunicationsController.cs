using IncidentRegistrationMvc.Business;
using IncidentRegistrationMvc.Models;
using Microsoft.AspNetCore.Mvc;
using IncidentRegistrationMvc.Services;

namespace IncidentRegistrationMvc.Controllers;

public class CommunicationsController : Controller
{
    private readonly IApplicationService _service;
    private readonly IAccessRightScopeService _accessScope;
    public CommunicationsController(IApplicationService service, IAccessRightScopeService accessScope)
    {
        _service = service;
        _accessScope = accessScope;
    }

    public async Task<IActionResult> Index(int? reportId)
    {
        int? userId = await ActiveUserIdAsync();
        if (!userId.HasValue) return RedirectToAction("Login", "Account");
        bool admin = IsAdmin();
        if (reportId.HasValue)
        {
            IQueryable<FormResponse> reports = _service.Query<FormResponse>();
            reports = admin ? await _accessScope.ScopeResponsesAsync(reports) : reports.Where(x => x.ReportedBy == userId);
            if (!await reports.AnyAsync(x => x.Id == reportId.Value)) return NotFound();
        }
        var query = _service.Query<ReportMessage>()
            .Where(x => x.SenderUserId == userId || x.RecipientUserId == userId);
        if (admin && !_accessScope.IsSuperAdmin)
        {
            IQueryable<FormResponse> permittedReports = await _accessScope.ScopeResponsesAsync(_service.Query<FormResponse>());
            IQueryable<int> permittedReportIds = permittedReports.Select(x => x.Id);
            query = query.Where(x => x.FormResponseId == null || permittedReportIds.Contains(x.FormResponseId.Value));
        }
        if (reportId.HasValue) query = query.Where(x => x.FormResponseId == reportId);
        ViewBag.ReportId = reportId;
        IQueryable<User> recipients = await GetPermittedRecipientsAsync(userId.Value, admin);
        ViewBag.Recipients = await recipients.OrderBy(x => x.Username).ToListAsync();
        var unread = await query.Where(x => x.RecipientUserId == userId && x.ReadOn == null).ToListAsync();
        unread.ForEach(x => x.ReadOn = DateTime.Now);
        await _service.SaveChangesAsync();
        return View(await query.OrderByDescending(x => x.CreatedOn).Take(200).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(int recipientUserId, string message, int? reportId)
    {
        int? userId = await ActiveUserIdAsync();
        if (!userId.HasValue) return RedirectToAction("Login", "Account");
        IQueryable<User> recipients = await GetPermittedRecipientsAsync(userId.Value, IsAdmin());
        if (string.IsNullOrWhiteSpace(message) || !await recipients.AnyAsync(x => x.UserId == recipientUserId))
            return RedirectToAction(nameof(Index), new { reportId });
        if (reportId.HasValue)
        {
            IQueryable<FormResponse> reports = _service.Query<FormResponse>();
            reports = IsAdmin() ? await _accessScope.ScopeResponsesAsync(reports) : reports.Where(x => x.ReportedBy == userId);
            var report = await reports.FirstOrDefaultAsync(x => x.Id == reportId.Value);
            if (report == null) return NotFound();
        }
        _service.Add(new ReportMessage { SenderUserId = userId.Value, RecipientUserId = recipientUserId, FormResponseId = reportId, Message = message.Trim() });
        _service.Add(new UserNotification { UserId = recipientUserId, Title = reportId.HasValue ? $"New reply on report #{reportId:0000}" : "New message", Message = message.Trim(), Url = Url.Action(nameof(Index), new { reportId }) });
        await _service.SaveChangesAsync();
        return RedirectToAction(nameof(Index), new { reportId });
    }

    [HttpGet]
    public async Task<IActionResult> Notifications()
    {
        int? userId = await ActiveUserIdAsync();
        if (!userId.HasValue) return Unauthorized();
        var items = await _service.Query<UserNotification>().Where(x => x.UserId == userId && x.ReadOn == null).OrderByDescending(x => x.CreatedOn).Take(10).Select(x => new { x.Id, x.Title, x.Message, x.Url, x.CreatedOn }).ToListAsync();
        return Json(items);
    }

    [HttpPost]
    public async Task<IActionResult> MarkNotificationsRead()
    {
        int? userId = await ActiveUserIdAsync();
        if (!userId.HasValue) return Unauthorized();
        await _service.MarkUnreadNotificationsReadAsync(userId.Value, DateTime.Now);
        return Ok();
    }

    private bool IsAdmin() => SystemRoles.IsAdministrator(HttpContext.Session.GetString("UserType"));
    private async Task<IQueryable<User>> GetPermittedRecipientsAsync(int userId, bool admin)
    {
        IQueryable<User> users = _service.Query<User>().Where(x => x.IsActive && x.UserId != userId);
        if (_accessScope.IsSuperAdmin) return users;

        IQueryable<User> scopedUsers = await _accessScope.ScopeUsersAsync(users);
        if (!admin)
            scopedUsers = scopedUsers.Where(x => x.UserType == "Admin");

        return scopedUsers
            .Concat(users.Where(x => x.UserType == SystemRoles.SuperAdmin || x.UserType == SystemRoles.SystemOwner))
            .Distinct();
    }
    private async Task<int?> ActiveUserIdAsync() { int? id = HttpContext.Session.GetInt32("UserId"); return id.HasValue && await _service.Query<User>().AnyAsync(x => x.UserId == id && x.IsActive) ? id : null; }
}
