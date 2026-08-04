using IncidentRegistrationMvc.Business;
using IncidentRegistrationMvc.Models;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using IncidentRegistrationMvc.Services;

namespace IncidentRegistrationMvc.Controllers;

public class LocationMachineMastersController : Controller
{
    private readonly IApplicationService _service;
    private readonly IAccessRightScopeService _accessScope;

    public LocationMachineMastersController(IApplicationService service, IAccessRightScopeService accessScope)
    {
        _service = service;
        _accessScope = accessScope;
    }

    [HttpGet("/LocationMachineMasters", Name = "MachineMasterIndex")]
    public async Task<IActionResult> Index(string? lifecycleStatus, string? ageClassification)
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        IQueryable<LocationMachineMaster> query = await _accessScope.ScopeMachinesAsync(_service.Query<LocationMachineMaster>());
        if (string.Equals(lifecycleStatus, "End of Life", StringComparison.OrdinalIgnoreCase))
            query = query.Where(x => LocationMachineMaster.EndOfLifeStatuses.Contains(x.LifecycleStatus));
        else if (!string.IsNullOrWhiteSpace(lifecycleStatus))
            query = query.Where(x => x.LifecycleStatus == lifecycleStatus);
        if (!string.IsNullOrWhiteSpace(ageClassification))
            query = query.Where(x => x.AgeClassification == ageClassification);
        ViewBag.LifecycleStatus = lifecycleStatus;
        ViewBag.AgeClassification = ageClassification;
        ViewBag.LifecycleStatuses = LocationMachineMaster.AllowedLifecycleStatuses;
        ViewBag.AgeClassifications = LocationMachineMaster.AllowedAgeClassifications;
        List<LocationMachineMaster> machines = await query
            .OrderByDescending(x => x.IsActive)
            .ThenBy(x => x.Location)
            .ThenBy(x => x.EchoMachine)
            .ToListAsync();

        return View(machines);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        await LoadTypeOptionsAsync();
        await LoadDeviceOptionsAsync();
        return View(new LocationMachineMaster());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LocationMachineMaster model)
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        Normalize(model);
        ValidateClassification(model);
        await ValidateTypeAsync(model.UserAccessRightId);
        await ValidateDeviceAsync(model.DeviceDropdownMasterId);

        if (!ModelState.IsValid)
        {
            await LoadTypeOptionsAsync();
            await LoadDeviceOptionsAsync();
            return View(model);
        }

        _service.Add(model);
        await _service.SaveChangesAsync();

        TempData["Success"] = "Machine registered successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        IQueryable<LocationMachineMaster> query = await _accessScope.ScopeMachinesAsync(_service.Query<LocationMachineMaster>());
        LocationMachineMaster? machine = await query.FirstOrDefaultAsync(x => x.Id == id);
        if (machine == null)
            return NotFound();

        await LoadTypeOptionsAsync(machine.UserAccessRightId);
        await LoadDeviceOptionsAsync(machine.DeviceDropdownMasterId);
        return View(machine);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(LocationMachineMaster model)
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        Normalize(model);
        ValidateClassification(model);
        await ValidateTypeAsync(model.UserAccessRightId);
        await ValidateDeviceAsync(model.DeviceDropdownMasterId);

        if (!ModelState.IsValid)
        {
            await LoadTypeOptionsAsync(model.UserAccessRightId);
            await LoadDeviceOptionsAsync(model.DeviceDropdownMasterId);
            return View(model);
        }

        IQueryable<LocationMachineMaster> query = await _accessScope.ScopeMachinesAsync(_service.Query<LocationMachineMaster>());
        LocationMachineMaster? machine = await query.FirstOrDefaultAsync(x => x.Id == model.Id);
        if (machine == null)
            return NotFound();

        string oldLifecycleStatus = machine.LifecycleStatus;
        machine.EchoMachine = model.EchoMachine;
        machine.DeviceDropdownMasterId = model.DeviceDropdownMasterId;
        machine.ClinicalEngNumber = model.ClinicalEngNumber;
        machine.Location = model.Location;
        machine.SerialNumber = model.SerialNumber;
        machine.PropertyTagNumber = model.PropertyTagNumber;
        machine.DateAcquired = model.DateAcquired;
        machine.Problems = model.Problems;
        machine.DateReported = model.DateReported;
        machine.ActionTaken = model.ActionTaken;
        machine.FinalActionRecommendation = model.FinalActionRecommendation;
        machine.WeeklyFilterCleaningDone = model.WeeklyFilterCleaningDone;
        machine.AnnualDueDate = model.AnnualDueDate;
        machine.UserAccessRightId = model.UserAccessRightId;
        machine.AnnualPreventiveDueDate = model.AnnualPreventiveDueDate;
        machine.WarrantyExpirationDate = model.WarrantyExpirationDate;
        machine.AgeClassification = model.AgeClassification;
        machine.LifecycleStatus = model.LifecycleStatus;
        machine.LifecycleStatusReason = model.LifecycleStatusReason;
        machine.IsActive = !LocationMachineMaster.EndOfLifeStatuses.Contains(model.LifecycleStatus);

        if (!string.Equals(oldLifecycleStatus, model.LifecycleStatus, StringComparison.OrdinalIgnoreCase))
        {
            _service.Add(new MachineStatusHistory
            {
                LocationMachineMasterId = machine.Id,
                OldStatus = oldLifecycleStatus,
                NewStatus = model.LifecycleStatus,
                Reason = model.LifecycleStatusReason,
                ChangedByUserId = HttpContext.Session.GetInt32("UserId")
            });
        }

        await _service.SaveChangesAsync();

        TempData["Success"] = "Machine updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        IQueryable<LocationMachineMaster> query = await _accessScope.ScopeMachinesAsync(_service.Query<LocationMachineMaster>());
        LocationMachineMaster? machine = await query.FirstOrDefaultAsync(x => x.Id == id);
        if (machine == null)
            return NotFound();

        machine.IsActive = false;
        await _service.SaveChangesAsync();

        TempData["Success"] = "Machine deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    private static void Normalize(LocationMachineMaster model)
    {
        model.EchoMachine = model.EchoMachine?.Trim() ?? string.Empty;
        model.ClinicalEngNumber = model.ClinicalEngNumber?.Trim() ?? string.Empty;
        model.Location = model.Location?.Trim() ?? string.Empty;
        model.SerialNumber = string.IsNullOrWhiteSpace(model.SerialNumber) ? null : model.SerialNumber.Trim();
        model.PropertyTagNumber = model.PropertyTagNumber?.Trim() ?? string.Empty;
        model.DateAcquired = string.IsNullOrWhiteSpace(model.DateAcquired) ? null : model.DateAcquired.Trim();
        model.Problems = string.IsNullOrWhiteSpace(model.Problems) ? null : model.Problems.Trim();
        model.DateReported = string.IsNullOrWhiteSpace(model.DateReported) ? null : model.DateReported.Trim();
        model.ActionTaken = string.IsNullOrWhiteSpace(model.ActionTaken) ? null : model.ActionTaken.Trim();
        model.FinalActionRecommendation = string.IsNullOrWhiteSpace(model.FinalActionRecommendation) ? null : model.FinalActionRecommendation.Trim();
        model.WeeklyFilterCleaningDone = string.IsNullOrWhiteSpace(model.WeeklyFilterCleaningDone) ? null : model.WeeklyFilterCleaningDone.Trim();
        model.AnnualDueDate = string.IsNullOrWhiteSpace(model.AnnualDueDate) ? null : model.AnnualDueDate.Trim();
        model.LifecycleStatusReason = string.IsNullOrWhiteSpace(model.LifecycleStatusReason) ? null : model.LifecycleStatusReason.Trim();
    }

    private void ValidateClassification(LocationMachineMaster model)
    {
        if (!LocationMachineMaster.AllowedAgeClassifications.Contains(model.AgeClassification))
            ModelState.AddModelError(nameof(model.AgeClassification), "Select a valid machine age.");
        if (!LocationMachineMaster.AllowedLifecycleStatuses.Contains(model.LifecycleStatus))
            ModelState.AddModelError(nameof(model.LifecycleStatus), "Select a valid lifecycle status.");
        if (LocationMachineMaster.EndOfLifeStatuses.Contains(model.LifecycleStatus) &&
            string.IsNullOrWhiteSpace(model.LifecycleStatusReason))
            ModelState.AddModelError(nameof(model.LifecycleStatusReason), "A reason is required for permanently unusable machines.");
    }

    private async Task LoadTypeOptionsAsync(int? selectedId = null)
    {
        IQueryable<UserAccessRight> query = _service.Query<UserAccessRight>().Where(x => x.IsActive);
        if (!_accessScope.IsSuperAdmin)
        {
            List<int> accessRightIds = await _accessScope.GetAssignedIdsAsync();
            query = query.Where(x => accessRightIds.Contains(x.Id));
        }
        ViewBag.TypeOptions = await query
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem
            {
                Text = x.Name,
                Value = x.Id.ToString(),
                Selected = selectedId.HasValue && x.Id == selectedId.Value
            })
            .ToListAsync();
    }

    private async Task LoadDeviceOptionsAsync(int? selectedId = null)
    {
        try
        {
            ViewBag.DeviceOptions = await _service.Query<DropdownMaster>()
                .Where(x => x.IsActive && x.Category == "Device")
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .Select(x => new SelectListItem
                {
                    Text = x.Name,
                    Value = x.Id.ToString(),
                    Selected = x.Id == selectedId
                })
                .ToListAsync();
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            ViewBag.DeviceOptions = new List<SelectListItem>
            {
                new() { Text = "Echo", Value = "1" },
                new() { Text = "TTE", Value = "2" },
                new() { Text = "ECG", Value = "3" },
                new() { Text = "Other", Value = "4" }
            };
        }
    }

    private async Task ValidateDeviceAsync(int? deviceId)
    {
        if (!deviceId.HasValue)
            return;

        bool validDevice = await _service.Query<DropdownMaster>()
            .AnyAsync(x => x.Id == deviceId.Value && x.IsActive && x.Category == "Device");

        if (!validDevice)
            ModelState.AddModelError(nameof(LocationMachineMaster.DeviceDropdownMasterId), "Please select a valid active device.");
    }

    private async Task ValidateTypeAsync(int? userAccessRightId)
    {
        if (!userAccessRightId.HasValue)
            return;

        bool validType = await _service.Query<UserAccessRight>()
            .AnyAsync(x => x.Id == userAccessRightId.Value && x.IsActive);

        if (validType && !_accessScope.IsSuperAdmin)
        {
            List<int> accessRightIds = await _accessScope.GetAssignedIdsAsync();
            validType = accessRightIds.Contains(userAccessRightId.Value);
        }

        if (!validType)
            ModelState.AddModelError(nameof(LocationMachineMaster.UserAccessRightId), "Please select a valid active type.");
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
}
