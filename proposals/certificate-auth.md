# Proposal: Certificate-Based Authentication

## Summary

Replace client secret authentication with certificate-based authentication for the Graph API app registration. Certificates are more secure (no plaintext secret to leak), don't require DPAPI storage of secrets, and are the Microsoft-recommended approach for confidential client apps.

## Current State

### AppRegistrationService.cs
Creates a 2-year client secret via `AddPassword`:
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

### GraphService.cs
Authenticates with `.WithClientSecret()`:
```csharp
var confidentialClient = ConfidentialClientApplicationBuilder
    .Create(credentials.ClientId)
    .WithAuthority($"https://login.microsoftonline.com/{credentials.TenantId}")
    .WithClientSecret(credentials.ClientSecret)
    .Build();
```

### CredentialStore.cs
Stores `StoredCredentials` (including plaintext secret) encrypted with DPAPI:
```csharp
var encrypted = ProtectedData.Protect(json, null, DataProtectionScope.CurrentUser);
```

### StoredCredentials.cs
Includes `ClientSecret` and `SecretExpiry` fields.

## Proposed Change

1. Generate a self-signed certificate during setup
2. Upload the certificate's public key to the app registration
3. Store the certificate in the Windows Certificate Store (CurrentUser\My)
4. Authenticate using `.WithCertificate()` instead of `.WithClientSecret()`
5. Store only the certificate thumbprint in credentials (no secret to protect)

## Implementation Details

### New: CertificateService.cs

```csharp
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

public sealed class CertificateService
{
    public static X509Certificate2 CreateSelfSignedCertificate(string subjectName, int validityYears = 2)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            $"CN={subjectName}",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true));

        var cert = request.CreateSelfSigned(
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddYears(validityYears));

        return cert;
    }

    public static void StoreCertificate(X509Certificate2 cert)
    {
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadWrite);
        store.Add(cert);
    }

    public static X509Certificate2? LoadByThumbprint(string thumbprint)
    {
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly);
        var results = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, false);
        return results.Count > 0 ? results[0] : null;
    }
}
```

### Modify: AppRegistrationService.cs

Replace `AddPassword` with `AddKeyCredential`:
```csharp
// Generate certificate
var cert = CertificateService.CreateSelfSignedCertificate(
    $"BeamMeUpScotty-{Environment.MachineName}");
CertificateService.StoreCertificate(cert);

// Add certificate to app registration
var keyCredential = new KeyCredential
{
    DisplayName = "BeamMeUpScotty Certificate",
    Type = "AsymmetricX509Cert",
    Usage = "Verify",
    Key = cert.GetRawCertData(),
    StartDateTime = cert.NotBefore,
    EndDateTime = cert.NotAfter,
};

await client.Applications[app.Id].PatchAsync(new Microsoft.Graph.Models.Application
{
    KeyCredentials = new List<KeyCredential> { keyCredential }
}, cancellationToken: ct);
```

Return `CertificateThumbprint` instead of `ClientSecret` in `AppRegistrationResult`.

### Modify: GraphService.cs

```csharp
public Task InitializeAsync(StoredCredentials credentials)
{
    var cert = CertificateService.LoadByThumbprint(credentials.CertificateThumbprint)
        ?? throw new InvalidOperationException("Certificate not found in store");

    var confidentialClient = ConfidentialClientApplicationBuilder
        .Create(credentials.ClientId)
        .WithAuthority($"https://login.microsoftonline.com/{credentials.TenantId}")
        .WithCertificate(cert)
        .Build();
    // ... rest unchanged
}
```

### Modify: StoredCredentials.cs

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

### Modify: CredentialStore.cs

Simplify — no longer need DPAPI since we're only storing a thumbprint reference (not a secret). Can still encrypt for defense-in-depth, but the thumbprint alone is not a credential.

### Modify: MainModel.cs

Update expiry check logic — change `SecretExpiry` → `CertificateExpiry`, update warning message text from "credentials" to "certificate".

## Acceptance Criteria

- [ ] Setup generates a self-signed RSA 2048 certificate
- [ ] Certificate stored in `CurrentUser\My` certificate store
- [ ] App registration uses `KeyCredentials` instead of `PasswordCredentials`
- [ ] Graph API calls authenticate via `.WithCertificate()`
- [ ] No client secret is stored anywhere on disk
- [ ] `StoredCredentials` contains thumbprint, not secret
- [ ] Existing expiry warning logic works with certificate expiry date
- [ ] Certificate is named descriptively (includes machine name)

## Estimated Effort

**Medium — 1-2 days**

Well-scoped changes across 4-5 files. Certificate APIs are straightforward in .NET.

## Dependencies

- None (can be done before or after WinUI 3 migration, but the code references will differ)
