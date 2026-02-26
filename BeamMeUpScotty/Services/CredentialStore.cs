using System.Security.Cryptography;
using System.Text.Json;
using BeamMeUpScotty.Models;

namespace BeamMeUpScotty.Services;

public sealed class CredentialStore : ICredentialStore
{
    private static readonly string StorePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BeamMeUpScotty", "credentials.enc");

    private readonly ILogger<CredentialStore> _logger;

    public CredentialStore(ILogger<CredentialStore> logger)
    {
        _logger = logger;
    }

    public StoredCredentials? Load()
    {
        if (!File.Exists(StorePath)) return null;
        try
        {
            var encrypted = File.ReadAllBytes(StorePath);
            var decrypted = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<StoredCredentials>(decrypted);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load credentials");
            return null;
        }
    }

    public void Save(StoredCredentials credentials)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(credentials);
        var encrypted = ProtectedData.Protect(json, null, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
        File.WriteAllBytes(StorePath, encrypted);
        _logger.LogInformation("Credentials saved");
    }

    public bool HasCredentials() => File.Exists(StorePath);

    public bool IsExpiringSoon(int warningDays = 30)
    {
        var creds = Load();
        if (creds is null) return false;
        return creds.CertificateExpiry <= DateTimeOffset.UtcNow.AddDays(warningDays);
    }
}
