using IncidentRegistrationMvc.Business;
using IncidentRegistrationMvc.Models;
using Microsoft.AspNetCore.Http;

namespace IncidentRegistrationMvc.Services;

public interface IAccessRightScopeService
{
    bool IsSuperAdmin { get; }
    bool IsSystemOwner { get; }
    Task<List<int>> GetAssignedIdsAsync();
    Task<IQueryable<LocationMachineMaster>> ScopeMachinesAsync(IQueryable<LocationMachineMaster> query);
    Task<IQueryable<FormResponse>> ScopeResponsesAsync(IQueryable<FormResponse> query);
    Task<IQueryable<User>> ScopeUsersAsync(IQueryable<User> query);
}

public sealed class AccessRightScopeService : IAccessRightScopeService
{
    private readonly IApplicationService _service;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AccessRightScopeService(IApplicationService service, IHttpContextAccessor httpContextAccessor)
    {
        _service = service;
        _httpContextAccessor = httpContextAccessor;
    }

    public bool IsSystemOwner => SystemRoles.IsSystemOwner(
        _httpContextAccessor.HttpContext?.Session.GetString("UserType"));

    // System owners and super admins both have organization-wide operational scope.
    public bool IsSuperAdmin => SystemRoles.IsSuperAdminOrOwner(
        _httpContextAccessor.HttpContext?.Session.GetString("UserType"));

    public async Task<List<int>> GetAssignedIdsAsync()
    {
        int? userId = _httpContextAccessor.HttpContext?.Session.GetInt32("UserId");
        if (!userId.HasValue) return [];

        return await _service.Query<UserAccessRightMapping>()
            .Where(x => x.UserId == userId.Value && x.UserAccessRight.IsActive)
            .Select(x => x.UserAccessRightId)
            .Distinct()
            .ToListAsync();
    }

    public async Task<IQueryable<LocationMachineMaster>> ScopeMachinesAsync(IQueryable<LocationMachineMaster> query)
    {
        if (IsSuperAdmin) return query;
        List<int> accessRightIds = await GetAssignedIdsAsync();
        return query.Where(x => x.UserAccessRightId.HasValue && accessRightIds.Contains(x.UserAccessRightId.Value));
    }

    public async Task<IQueryable<User>> ScopeUsersAsync(IQueryable<User> query)
    {
        if (IsSuperAdmin) return query;
        List<int> accessRightIds = await GetAssignedIdsAsync();
        return query.Where(x => x.AccessRights.Any(right => accessRightIds.Contains(right.UserAccessRightId)));
    }

    public async Task<IQueryable<FormResponse>> ScopeResponsesAsync(IQueryable<FormResponse> responses)
    {
        if (IsSuperAdmin) return responses;

        IQueryable<LocationMachineMaster> permittedMachines =
            await ScopeMachinesAsync(_service.Query<LocationMachineMaster>());

        IQueryable<FormResponse> matchedByClinicalNumber =
            from response in responses
            join machine in permittedMachines
                on response.ClinicalEngNumber equals machine.ClinicalEngNumber
            where response.ClinicalEngNumber != null
            select response;

        IQueryable<FormResponse> matchedByMachineDetails =
            from response in responses
            join machine in permittedMachines
                on new { response.Location, response.EchoMachine, response.Device }
                equals new
                {
                    Location = (string?)machine.Location,
                    EchoMachine = (string?)machine.EchoMachine,
                    Device = (string?)(machine.DeviceDropdownMaster != null
                        ? machine.DeviceDropdownMaster.Name
                        : "Echo")
                }
            select response;

        return matchedByClinicalNumber.Union(matchedByMachineDetails);
    }
}
