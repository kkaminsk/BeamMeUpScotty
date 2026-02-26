# Proposal 03: Replace Client Secret with Certificate-Based Authentication

## Summary

Replace the current client secret authentication with certificate-based authentication for the Graph API service principal. Certificates are more secure (no secret to leak), don't require DPAPI storage, and are the Microsoft-recommended approach for daemon applications.

## Current State

### Secret Creation (`AppRegistrationService.cs`)
```csharp
var secret = await client.Applications[app.Id].AddPassword.PostAsync(
    new AddPasswordPostRequestBody
    {
        PasswordCredential = new PasswordCredential
        {
            DisplayName = "AutopilotUploader",
            EndDateTime = DateTimeOffset.UtcNow.AddYears(2)
        }
    }, cancellationToken: ct);
```

### Secret Storage (`CredentialStore.cs`)
```csharp
// DPAPI-encrypted JSON file at %LOCALAPPDATA%\BeamMeUpScotty\credentials.enc
var json = JsonSerializer.SerializeToUtf8Bytes(credentials);
var encrypted = ProtectedData.Protect(json, null, DataProtectionScope.CurrentUser);
File.WriteAllBytes(StorePath, encrypted);
```

### Secret Usage (`GraphService.cs`)
```csharp
var confidentialClient = ConfidentialClientApplicationBuilder
    .Create(credentials.ClientId)
    .WithAuthority($"https://login.microsoftonline.com/{credentials.TenantId}")
    .WithClientSecret(credentials.ClientSecret)
    .Build();
```

### Stored Credential Model (`StoredCredentials.cs`)
```csharp
public sealed record StoredCredentials(
    string TenantId, string ClientId, string ClientSecret,
    string AppObjectId, string ConfiguredBy,
    DateTimeOffset ConfiguredAt, DateTimeOffset SecretExpiry);
```

## Proposed Change

### 1. Generate Self-Signed Certificate During Setup

In `AppRegistrationService.CreateAppRegistrationAsync`:

```csharp
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

// Generate a self-signed certificate
var certSubject = $"CN=BeamMeUpScotty-{Environment.MachineName}";
using var rsa = RSA.Create(2048);
var certRequest = new CertificateRequest(certSubject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

certRequest.CertificateExtensions.Add(
    new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true));

var notBefore = DateTimeOffset.UtcNow;
var notAfter = notBefore.AddYears(2);

var cert = certRequest.CreateSelfSigned(notBefore, notAfter);

// Export and store in CurrentUser certificate store
var certWithKey = new X509Certificate2(
    cert.Export(X509ContentType.Pfx), (string?)null,
    X509KeyStorageFlags.PersistKeySet | X509KeyStorageFlags.UserKeySet);

using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
store.Open(OpenFlags.ReadWrite);
store.Add(certWithKey);
store.Close();
```

### 2. Attach Certificate to App Registration

Replace `AddPassword` with `AddKey` (key credentials):

```csharp
// Instead of client.Applications[app.Id].AddPassword.PostAsync(...)
// Patch the application with key credentials

var keyCredential = new KeyCredential
{
    DisplayName = "BeamMeUpScotty Certificate",
    Type = "AsymmetricX509Cert",
    Usage = "Verify",
    Key = cert.GetRawCertData(),
    StartDateTime = notBefore,
    EndDateTime = notAfter,
};

await client.Applications[app.Id].PatchAsync(new Microsoft.Graph.Models.Application
{
    KeyCredentials = new List<KeyCredential> { keyCredential }
}, cancellationToken: ct);
```

### 3. Update StoredCredentials Model

```csharp
public sealed record StoredCredentials(
    string TenantId,
    string ClientId,
    string CertificateThumbprint,  // was: ClientSecret
    string AppObjectId,
    string ConfiguredBy,
    DateTimeOffset ConfiguredAt,
    DateTimeOffset CertificateExpiry);  // was: SecretExpiry
```

### 4. Update GraphService Authentication

```csharp
public Task InitializeAsync(StoredCredentials credentials)
{
    // Load certificate from store by thumbprint
    using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
    store.Open(OpenFlags.ReadOnly);
    var certs = store.Certificates.Find(
        X509FindType.FindByThumbprint, credentials.CertificateThumbprint, false);

    if (certs.Count == 0)
        throw new InvalidOperationException(
            $"Certificate with thumbprint {credentials.CertificateThumbprint} not found. Please re-run setup.");

    var cert = certs[0];

    var confidentialClient = ConfidentialClientApplicationBuilder
        .Create(credentials.ClientId)
        .WithAuthority($"https://login.microsoftonline.com/{credentials.TenantId}")
        .WithCertificate(cert)  // was: .WithClientSecret(credentials.ClientSecret)
        .Build();

    var authProvider = new BaseBearerTokenAuthenticationProvider(
        new TokenProvider(confidentialClient));
    _client = new GraphServiceClient(authProvider);
    return Task.CompletedTask;
}
```

### 5. Update CredentialStore

The credential store becomes simpler — no DPAPI needed since the certificate private key is protected by the Windows certificate store:

```csharp
public sealed class CredentialStore : ICredentialStore
{
    private static readonly string StorePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BeamMeUpScotty", "config.json");  // No longer encrypted

    public StoredCredentials? Load()
    {
        if (!File.Exists(StorePath)) return null;
        var json = File.ReadAllText(StorePath);
        return JsonSerializer.Deserialize<StoredCredentials>(json);
    }

    public void Save(StoredCredentials credentials)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
        File.WriteAllText(StorePath, JsonSerializer.Serialize(credentials,
            new JsonSerializerOptions { WriteIndented = true }));
    }

    public bool IsExpiringSoon(int warningDays = 30)
    {
        var creds = Load();
        if (creds is null) return false;
        return creds.CertificateExpiry <= DateTimeOffset.UtcNow.AddDays(warningDays);
    }
}
```

> **Note:** The config file only stores the thumbprint (a public identifier), not the private key. The private key lives in the Windows certificate store, protected by the OS. DPAPI is no longer needed.

### 6. Remove DPAPI Dependency

```xml
<!-- Remove from .csproj -->
<!-- <PackageReference Include="System.Security.Cryptography.ProtectedData" /> -->
```

## Files to Modify

| File | Change |
|---|---|
| `Services/AppRegistrationService.cs` | Generate cert, attach key credential instead of password |
| `Services/GraphService.cs` | `.WithCertificate()` instead of `.WithClientSecret()` |
| `Services/CredentialStore.cs` | Store thumbprint, remove DPAPI |
| `Models/StoredCredentials.cs` | Replace `ClientSecret` → `CertificateThumbprint` |
| `Presentation/SetupModel.cs` | Update credential construction |
| `Presentation/MainModel.cs` | Update expiry warning text |
| `BeamMeUpScotty.csproj` | Remove `System.Security.Cryptography.ProtectedData` |

## Acceptance Criteria

- [ ] Setup generates a self-signed certificate and stores it in `CurrentUser\My`
- [ ] Certificate is attached to the Entra ID app registration as a key credential
- [ ] No client secret is created or stored
- [ ] `GraphService` authenticates using the certificate
- [ ] Config file stores only the certificate thumbprint (not the private key)
- [ ] `System.Security.Cryptography.ProtectedData` package is removed
- [ ] Expiry warning still works (checks certificate expiry date)
- [ ] Certificate subject includes machine name for identification
- [ ] Re-running setup replaces the old certificate

## Estimated Effort

**Medium — 2 days**

Well-scoped change with clear before/after. Certificate APIs are straightforward in .NET.

## Dependencies

- **None** (can be done independently or after proposal 01)
- **Related**: Proposal 10 (PowerShell setup script should also generate certificates)
