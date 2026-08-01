using IncidentRegistrationMvc.Business;
using IncidentRegistrationMvc.Models;
using Microsoft.AspNetCore.Mvc;

namespace IncidentRegistrationMvc.Controllers;

public class ApprovedEmailDomainsController : Controller
{
    private readonly IApplicationService _service;
    public ApprovedEmailDomainsController(IApplicationService service) => _service = service;

    public async Task<IActionResult> Index()
    {
        IActionResult? auth = await EnsureSuperAdminAsync();
        if (auth != null) return auth;
        return View(await _service.Query<ApprovedEmailDomain>().OrderBy(x => x.Domain).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(string domain)
    {
        IActionResult? auth = await EnsureSuperAdminAsync();
        if (auth != null) return auth;
        domain = Normalize(domain);
        if (string.IsNullOrWhiteSpace(domain) || !domain.Contains('.'))
            TempData["Error"] = "Enter a valid domain, for example kfshrc.edu.sa.";
        else if (await _service.Query<ApprovedEmailDomain>().AnyAsync(x => x.Domain == domain))
            TempData["Error"] = "That domain is already configured.";
        else
        {
            _service.Add(new ApprovedEmailDomain { Domain = domain });
            await _service.SaveChangesAsync();
            TempData["Success"] = $"@{domain} is now approved.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int id)
    {
        IActionResult? auth = await EnsureSuperAdminAsync();
        if (auth != null) return auth;
        ApprovedEmailDomain? item = await _service.FindAsync<ApprovedEmailDomain>(id);
        if (item == null) return NotFound();
        item.IsActive = !item.IsActive;
        await _service.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private static string Normalize(string? value) => (value ?? "").Trim().TrimStart('@').ToLowerInvariant();

    private async Task<IActionResult?> EnsureSuperAdminAsync()
    {
        if (HttpContext.Session.GetString("IsLoggedIn") != "true")
            return RedirectToAction("Login", "Account");
        int? userId = HttpContext.Session.GetInt32("UserId");
        if (!userId.HasValue || !await _service.Query<User>().AnyAsync(x => x.UserId == userId && x.IsActive))
            return RedirectToAction("Login", "Account");
        return SystemRoles.IsSystemOwner(HttpContext.Session.GetString("UserType"))
            ? null : Forbid();
    }
}
