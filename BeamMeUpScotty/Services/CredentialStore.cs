using System.Security.Cryptography;
using System.Text.Json;
using BeamMeUpScotty.Models;

namespace BeamMeUpScotty.Services;

public sealed class CredentialStore : ICredentialStore
{
    private static readonly string StorePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BeamMeUpScotty", "credentials.enc");

    public StoredCredentials? Load()
    {
        if (!File.Exists(StorePath)) return null;
        var encrypted = File.ReadAllBytes(StorePath);
        var decrypted = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
        return JsonSerializer.Deserialize<StoredCredentials>(decrypted);
    }

    public void Save(StoredCredentials credentials)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(credentials);
        var encrypted = ProtectedData.Protect(json, null, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
        File.WriteAllBytes(StorePath, encrypted);
    }

    public bool HasCredentials() => File.Exists(StorePath);

    public bool IsExpiringSoon(int warningDays = 30)
    {
        var creds = Load();
        if (creds is null) return false;
        return creds.SecretExpiry <= DateTimeOffset.UtcNow.AddDays(warningDays);
    }
}
