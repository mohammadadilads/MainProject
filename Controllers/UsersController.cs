using IncidentRegistrationMvc.Business;
using IncidentRegistrationMvc.Models;
using IncidentRegistrationMvc.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;

namespace IncidentRegistrationMvc.Controllers;

public class UsersController : Controller
{
    private readonly IApplicationService _service;
    private readonly IAccessRightScopeService _accessScope;
    private readonly PasswordHasher<User> _passwordHasher = new();

    public UsersController(IApplicationService service, IAccessRightScopeService accessScope)
    {
        _service = service;
        _accessScope = accessScope;
    }

    public async Task<IActionResult> Index()
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        string? currentRole = HttpContext.Session.GetString("UserType");
        bool systemOwner = SystemRoles.IsSystemOwner(currentRole);
        bool superAdmin = SystemRoles.IsSuperAdminOrOwner(currentRole);
        IQueryable<User> query = _service.Query<User>()
            .Where(x => x.UserType == SystemRoles.User ||
                        (superAdmin && x.UserType == SystemRoles.Admin) ||
                        (systemOwner && x.UserType == SystemRoles.SuperAdmin));
        query = await _accessScope.ScopeUsersAsync(query);
        List<User> users = await query
            .OrderByDescending(x => x.IsActive)
            .ThenBy(x => x.Username)
            .ToListAsync();

        return View(users);
    }

    [HttpGet]
    public async Task<IActionResult> Register()
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        return View(await BuildRegistrationModelAsync(new UserRegistrationViewModel()));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(UserRegistrationViewModel model)
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        model.Username = model.Username.Trim();
        model.Email = model.Email.Trim();
        await ValidateApprovedEmailDomainAsync(model.Email);
        ValidateRoleAssignment(model.UserType);

        if (await _service.Query<User>().AnyAsync(x => x.Username == model.Username))
        {
            ModelState.AddModelError(nameof(model.Username), "Username already exists.");
        }

        if (await _service.Query<User>().AnyAsync(x => x.Email == model.Email))
        {
            ModelState.AddModelError(nameof(model.Email), "Email already exists.");
        }

        await ValidateAccessRightsAsync(model.SelectedAccessRightIds);

        if (!ModelState.IsValid)
        {
            return View(await BuildRegistrationModelAsync(model));
        }

        User user = new()
        {
            Username = model.Username,
            Email = model.Email,
            UserType = model.UserType,
            IsActive = true,
            CreatedAt = DateTime.Now
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, model.Password);

        AddAccessRights(user, model.SelectedAccessRightIds);

        _service.Add(user);
        await _service.SaveChangesAsync();

        TempData["Success"] = "User registered successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        IQueryable<User> query = await _accessScope.ScopeUsersAsync(_service.Query<User>());
        User? user = await query.FirstOrDefaultAsync(x => x.UserId == id);

        if (user == null)
            return NotFound();
        if (!CanManage(user) || !await CanManageAccessRightsAsync(user)) return Forbid();

        UserEditViewModel model = new()
        {
            UserId = user.UserId,
            Username = user.Username,
            Email = user.Email,
            UserType = user.UserType,
            IsActive = user.IsActive,
            SelectedAccessRightIds = user.AccessRights.Select(x => x.UserAccessRightId).ToList()
        };

        return View(await BuildEditModelAsync(model));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UserEditViewModel model)
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        model.Username = model.Username.Trim();
        model.Email = model.Email.Trim();
        await ValidateApprovedEmailDomainAsync(model.Email);
        ValidateRoleAssignment(model.UserType);

        IQueryable<User> query = await _accessScope.ScopeUsersAsync(_service.Query<User>());
        User? user = await query.FirstOrDefaultAsync(x => x.UserId == model.UserId);

        if (user == null)
            return NotFound();
        if (!CanManage(user) || !await CanManageAccessRightsAsync(user)) return Forbid();

        if (await _service.Query<User>().AnyAsync(x => x.UserId != model.UserId && x.Username == model.Username))
        {
            ModelState.AddModelError(nameof(model.Username), "Username already exists.");
        }

        if (await _service.Query<User>().AnyAsync(x => x.UserId != model.UserId && x.Email == model.Email))
        {
            ModelState.AddModelError(nameof(model.Email), "Email already exists.");
        }

        await ValidateAccessRightsAsync(model.SelectedAccessRightIds);

        if (!ModelState.IsValid)
        {
            return View(await BuildEditModelAsync(model));
        }

        user.Username = model.Username;
        user.Email = model.Email;
        user.UserType = model.UserType;
        user.IsActive = model.IsActive;

        if (!string.IsNullOrWhiteSpace(model.NewPassword))
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, model.NewPassword);
        }

        user.AccessRights.Clear();
        AddAccessRights(user, model.SelectedAccessRightIds);

        await _service.SaveChangesAsync();

        TempData["Success"] = "User updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        IActionResult? authResult = await EnsureAdminAsync();
        if (authResult != null)
            return authResult;

        int? currentUserId = HttpContext.Session.GetInt32("UserId");
        if (currentUserId == id)
        {
            TempData["Error"] = "You cannot delete your own logged-in account.";
            return RedirectToAction(nameof(Index));
        }

        IQueryable<User> query = await _accessScope.ScopeUsersAsync(_service.Query<User>());
        User? user = await query.FirstOrDefaultAsync(x => x.UserId == id);
        if (user == null)
            return NotFound();
        if (!CanManage(user) || !await CanManageAccessRightsAsync(user)) return Forbid();

        user.IsActive = false;
        await _service.SaveChangesAsync();

        TempData["Success"] = "User deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<UserRegistrationViewModel> BuildRegistrationModelAsync(UserRegistrationViewModel model)
    {
        model.AccessRightOptions = await BuildAccessRightOptionsAsync(model.SelectedAccessRightIds);
        return model;
    }

    private async Task<UserEditViewModel> BuildEditModelAsync(UserEditViewModel model)
    {
        model.AccessRightOptions = await BuildAccessRightOptionsAsync(model.SelectedAccessRightIds);
        return model;
    }

    private async Task<List<SelectListItem>> BuildAccessRightOptionsAsync(List<int> selectedIds)
    {
        IQueryable<UserAccessRight> query = _service.Query<UserAccessRight>().Where(x => x.IsActive);
        if (!_accessScope.IsSuperAdmin)
        {
            List<int> accessRightIds = await _accessScope.GetAssignedIdsAsync();
            query = query.Where(x => accessRightIds.Contains(x.Id));
        }
        return await query
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem
            {
                Text = x.Name,
                Value = x.Id.ToString(),
                Selected = selectedIds.Contains(x.Id)
            })
            .ToListAsync();
    }

    private async Task ValidateAccessRightsAsync(List<int> selectedAccessRightIds)
    {
        List<int> activeAccessRightIds = await _service.Query<UserAccessRight>()
            .Where(x => x.IsActive)
            .Select(x => x.Id)
            .ToListAsync();

        if (!_accessScope.IsSuperAdmin)
        {
            List<int> accessRightIds = await _accessScope.GetAssignedIdsAsync();
            activeAccessRightIds = activeAccessRightIds.Intersect(accessRightIds).ToList();
        }

        if (selectedAccessRightIds.Except(activeAccessRightIds).Any())
        {
            ModelState.AddModelError(nameof(UserRegistrationViewModel.SelectedAccessRightIds), "Please select valid access rights.");
        }
    }

    private static void AddAccessRights(User user, List<int> selectedAccessRightIds)
    {
        foreach (int accessRightId in selectedAccessRightIds.Distinct())
        {
            user.AccessRights.Add(new UserAccessRightMapping
            {
                User = user,
                UserAccessRightId = accessRightId
            });
        }
    }

    private async Task ValidateApprovedEmailDomainAsync(string email)
    {
        string domain = email.Split('@').LastOrDefault()?.ToLowerInvariant() ?? string.Empty;
        List<string> approved;
        try
        {
            approved = await _service.Query<ApprovedEmailDomain>()
                .Where(x => x.IsActive).Select(x => x.Domain.ToLower()).ToListAsync();
        }
        catch (SqlException ex) when (ex.Number is 208 or 207)
        {
            approved = [];
        }

        // Safe initial policy for installations that have not run the feature migration yet.
        bool valid = approved.Count > 0
            ? approved.Contains(domain)
            : string.Equals(domain, "kfshrc.edu.sa", StringComparison.OrdinalIgnoreCase);
        if (!valid)
            ModelState.AddModelError(nameof(UserRegistrationViewModel.Email),
                "Please use an approved work email address. Contact an administrator to approve another domain.");
    }

    private async Task<IActionResult?> EnsureAdminAsync()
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

        return null;
    }

    private async Task<bool> IsActiveLoggedInUserAsync()
    {
        int? userId = HttpContext.Session.GetInt32("UserId");
        return userId.HasValue && await _service.Query<User>().AnyAsync(x => x.UserId == userId && x.IsActive);
    }

    private bool IsAdmin()
    {
        return SystemRoles.IsAdministrator(HttpContext.Session.GetString("UserType"));
    }

    private void ValidateRoleAssignment(string role)
    {
        string? currentRole = HttpContext.Session.GetString("UserType");
        string[] allowed = SystemRoles.IsSystemOwner(currentRole)
            ? [SystemRoles.User, SystemRoles.Admin, SystemRoles.SuperAdmin]
            : SystemRoles.IsSuperAdminOrOwner(currentRole)
                ? [SystemRoles.User, SystemRoles.Admin]
                : [SystemRoles.User];
        if (!allowed.Contains(role, StringComparer.OrdinalIgnoreCase))
            ModelState.AddModelError("UserType", "You are not allowed to assign this role.");
    }

    private bool CanManage(User user) =>
        !SystemRoles.IsSystemOwner(user.UserType) &&
        (SystemRoles.IsSystemOwner(HttpContext.Session.GetString("UserType")) ||
         (!string.Equals(user.UserType, SystemRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase) &&
          (SystemRoles.IsSuperAdminOrOwner(HttpContext.Session.GetString("UserType")) ||
           string.Equals(user.UserType, SystemRoles.User, StringComparison.OrdinalIgnoreCase))));

    private async Task<bool> CanManageAccessRightsAsync(User user)
    {
        if (_accessScope.IsSuperAdmin) return true;
        List<int> accessRightIds = await _accessScope.GetAssignedIdsAsync();
        return user.AccessRights.All(x => accessRightIds.Contains(x.UserAccessRightId));
    }
}
