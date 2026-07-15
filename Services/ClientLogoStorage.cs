using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace IncidentRegistrationMvc.Services;

public sealed class ClientLogoStorage : IClientLogoStorage
{
    private const long MaximumFileSize = 2 * 1024 * 1024;
    private static readonly string[] AllowedExtensions = [".png", ".jpg", ".webp"];
    private readonly IWebHostEnvironment _environment;

    public ClientLogoStorage(IWebHostEnvironment environment) => _environment = environment;

    public string? GetLogoUrl(int clientId, string? logoPath)
    {
        string extension = NormalizeExtension(Path.GetExtension(logoPath ?? string.Empty));
        string expectedPath = $"/uploads/client-logos/client-{clientId}{extension}";
        if (!AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) ||
            !string.Equals(logoPath, expectedPath, StringComparison.OrdinalIgnoreCase))
            return null;

        string filePath = GetFilePath(clientId, extension);
        return File.Exists(filePath) ? $"{expectedPath}?v={File.GetLastWriteTimeUtc(filePath).Ticks}" : null;
    }

    public bool TryValidate(IFormFile logoFile, out string? errorMessage)
    {
        errorMessage = null;
        if (logoFile.Length == 0)
        {
            errorMessage = "Please select a non-empty logo file.";
            return false;
        }

        if (logoFile.Length > MaximumFileSize)
        {
            errorMessage = "The logo must be 2 MB or smaller.";
            return false;
        }

        string extension = NormalizeExtension(Path.GetExtension(logoFile.FileName));
        if (!AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            errorMessage = "The logo must be a PNG, JPG, or WebP image.";
            return false;
        }

        using Stream stream = logoFile.OpenReadStream();
        Span<byte> header = stackalloc byte[12];
        int bytesRead = stream.Read(header);
        bool hasValidSignature = extension switch
        {
            ".png" => bytesRead >= 8 && header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".jpg" => bytesRead >= 3 && header[0] == 0xff && header[1] == 0xd8 && header[2] == 0xff,
            ".webp" => bytesRead >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8),
            _ => false
        };

        if (!hasValidSignature)
        {
            errorMessage = "The selected file does not contain a valid supported image.";
            return false;
        }

        return true;
    }

    public async Task<string> SaveAsync(int clientId, IFormFile logoFile, CancellationToken cancellationToken = default)
    {
        if (!TryValidate(logoFile, out string? errorMessage))
            throw new InvalidDataException(errorMessage);

        string extension = NormalizeExtension(Path.GetExtension(logoFile.FileName));
        string directory = GetLogoDirectory();
        Directory.CreateDirectory(directory);

        string destinationPath = GetFilePath(clientId, extension);
        string temporaryPath = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
        try
        {
            await using (FileStream stream = new(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await logoFile.CopyToAsync(stream, cancellationToken);

            File.Move(temporaryPath, destinationPath, true);
            DeleteOtherFormats(clientId, destinationPath);
            return $"/uploads/client-logos/client-{clientId}{extension}";
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    public void Delete(int clientId)
    {
        foreach (string extension in AllowedExtensions)
        {
            string filePath = GetFilePath(clientId, extension);
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
    }

    private void DeleteOtherFormats(int clientId, string retainedPath)
    {
        foreach (string extension in AllowedExtensions)
        {
            string filePath = GetFilePath(clientId, extension);
            if (!string.Equals(filePath, retainedPath, StringComparison.OrdinalIgnoreCase) && File.Exists(filePath))
                File.Delete(filePath);
        }
    }

    private string GetFilePath(int clientId, string extension) =>
        Path.Combine(GetLogoDirectory(), $"client-{clientId}{extension}");

    private string GetLogoDirectory() => Path.Combine(_environment.WebRootPath, "uploads", "client-logos");

    private static string NormalizeExtension(string extension) =>
        string.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase) ? ".jpg" : extension.ToLowerInvariant();
}
