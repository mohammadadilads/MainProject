using Microsoft.AspNetCore.Http;

namespace IncidentRegistrationMvc.Services;

public interface IClientLogoStorage
{
    string? GetLogoUrl(int clientId, string? logoPath);

    bool TryValidate(IFormFile logoFile, out string? errorMessage);

    Task<string> SaveAsync(int clientId, IFormFile logoFile, CancellationToken cancellationToken = default);

    void Delete(int clientId);
}
