using IncidentRegistrationMvc.Business;
using IncidentRegistrationMvc.Models;
using IncidentRegistrationMvc.Services;
using Microsoft.AspNetCore.Mvc;

namespace IncidentRegistrationMvc.Controllers;

public class ConfigureClientsController : Controller
{
    private readonly IApplicationService _service;
    private readonly IClientLogoStorage _clientLogoStorage;

    public ConfigureClientsController(IApplicationService service, IClientLogoStorage clientLogoStorage)
    {
        _service = service;
        _clientLogoStorage = clientLogoStorage;
    }

    public async Task<IActionResult> Index()
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        ConfigureClient? client = await _service.Query<ConfigureClient>()
            .OrderByDescending(x => x.IsActive)
            .ThenByDescending(x => x.UpdatedOn ?? x.CreatedOn)
            .FirstOrDefaultAsync();

        if (client == null)
        {
            client = new ConfigureClient
            {
                ProjectTitle = "Equipment Maintenance & Reporting System",
                ClientName = "Hospital CMMS",
                IsActive = true,
                CreatedOn = DateTime.Now
            };

            _service.Add(client);
            await _service.SaveChangesAsync();
        }

        SetLogoViewData(client.Id, client.LogoPath);
        return View(client);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ConfigureClient model, IFormFile? logoFile, bool removeLogo)
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        Normalize(model);

        if (logoFile != null && !_clientLogoStorage.TryValidate(logoFile, out string? logoError))
            ModelState.AddModelError("LogoFile", logoError!);

        if (!ModelState.IsValid)
        {
            ConfigureClient? storedClient = await _service.FindAsync<ConfigureClient>(model.Id);
            SetLogoViewData(model.Id, storedClient?.LogoPath);
            return View(model);
        }

        ConfigureClient? client = await _service.FindAsync<ConfigureClient>(model.Id);
        if (client == null)
        {
            client = new ConfigureClient { CreatedOn = DateTime.Now };
            _service.Add(client);
        }

        client.ProjectTitle = model.ProjectTitle;
        client.ClientName = model.ClientName;
        client.ContactNo = model.ContactNo;
        client.Email = model.Email;
        client.Website = model.Website;
        client.Address = model.Address;
        client.City = model.City;
        client.Country = model.Country;
        client.SupportContact = model.SupportContact;
        client.SupportEmail = model.SupportEmail;
        client.IsActive = model.IsActive;
        client.UpdatedOn = DateTime.Now;

        if (logoFile != null)
            client.LogoPath = await _clientLogoStorage.SaveAsync(client.Id, logoFile, HttpContext.RequestAborted);
        else if (removeLogo)
        {
            _clientLogoStorage.Delete(client.Id);
            client.LogoPath = null;
        }

        await _service.SaveChangesAsync();

        TempData["Success"] = "Client configuration saved successfully.";
        return RedirectToAction(nameof(Index));
    }

    private void SetLogoViewData(int clientId, string? logoPath) =>
        ViewBag.LogoUrl = _clientLogoStorage.GetLogoUrl(clientId, logoPath);

    private static void Normalize(ConfigureClient model)
    {
        model.ProjectTitle = model.ProjectTitle.Trim();
        model.ClientName = string.IsNullOrWhiteSpace(model.ClientName) ? null : model.ClientName.Trim();
        model.ContactNo = string.IsNullOrWhiteSpace(model.ContactNo) ? null : model.ContactNo.Trim();
        model.Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();
        model.Website = string.IsNullOrWhiteSpace(model.Website) ? null : model.Website.Trim();
        model.Address = string.IsNullOrWhiteSpace(model.Address) ? null : model.Address.Trim();
        model.City = string.IsNullOrWhiteSpace(model.City) ? null : model.City.Trim();
        model.Country = string.IsNullOrWhiteSpace(model.Country) ? null : model.Country.Trim();
        model.SupportContact = string.IsNullOrWhiteSpace(model.SupportContact) ? null : model.SupportContact.Trim();
        model.SupportEmail = string.IsNullOrWhiteSpace(model.SupportEmail) ? null : model.SupportEmail.Trim();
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

        if (!new[] { "Admin", "SuperAdmin" }.Contains(HttpContext.Session.GetString("UserType"), StringComparer.OrdinalIgnoreCase))
            return RedirectToAction("Create", "Registration");

        return null;
    }
}
