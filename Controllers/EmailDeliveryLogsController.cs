using IncidentRegistrationMvc.Business;
using IncidentRegistrationMvc.Models;
using Microsoft.AspNetCore.Mvc;

namespace IncidentRegistrationMvc.Controllers;

public class EmailDeliveryLogsController : Controller
{
    private readonly IApplicationService _service;
    public EmailDeliveryLogsController(IApplicationService service) => _service = service;

    public async Task<IActionResult> Index(string? status)
    {
        IActionResult? auth = await EnsureAdminAsync();
        if (auth != null) return auth;
        IQueryable<EmailDeliveryLog> query = _service.Query<EmailDeliveryLog>();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.DeliveryStatus == status);
        ViewBag.Status = status;
        return View(await query.OrderByDescending(x => x.Id).Take(500).ToListAsync());
    }

    public async Task<IActionResult> Details(long id)
    {
        IActionResult? auth = await EnsureAdminAsync();
        if (auth != null) return auth;
        EmailDeliveryLog? item = await _service.FindAsync<EmailDeliveryLog>(id);
        return item == null ? NotFound() : View(item);
    }

    private async Task<IActionResult?> EnsureAdminAsync()
    {
        if (HttpContext.Session.GetString("IsLoggedIn") != "true")
            return RedirectToAction("Login", "Account");
        int? userId = HttpContext.Session.GetInt32("UserId");
        bool active = userId.HasValue && await _service.Query<User>().AnyAsync(x => x.UserId == userId && x.IsActive);
        if (!active) return RedirectToAction("Login", "Account");
        return SystemRoles.IsSuperAdminOrOwner(HttpContext.Session.GetString("UserType"))
            ? null : Forbid();
    }
}
