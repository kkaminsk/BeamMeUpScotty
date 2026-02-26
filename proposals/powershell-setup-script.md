# Proposal: PowerShell Setup Script

## Summary

Add a PowerShell script alternative for app registration setup, for IT admins who prefer CLI over GUI or need to automate the setup process.

## Current State

Setup is only available through the GUI (`SetupPage.xaml` / `SetupModel.cs`), which:
1. Authenticates interactively via MSAL
2. Creates an app registration via Graph API
3. Creates a client secret (to be replaced with certificate per `certificate-auth.md`)
4. Creates a service principal
5. Grants admin consent for `DeviceManagementServiceConfig.ReadWrite.All`
6. Saves credentials via DPAPI

## Proposed Change

Create `scripts/Setup-BeamMeUpScotty.ps1` that performs the same operations using PowerShell and Microsoft Graph PowerShell SDK.

## Implementation Details

### New File: scripts/Setup-BeamMeUpScotty.ps1

```powershell
#Requires -Modules Microsoft.Graph.Applications, Microsoft.Graph.Identity.SignIns
<#
.SYNOPSIS
    Sets up the BeamMeUpScotty app registration in Entra ID.

.DESCRIPTION
    Creates an app registration with DeviceManagementServiceConfig.ReadWrite.All permission,
    generates a self-signed certificate for authentication, grants admin consent,
    and outputs the configuration needed by BeamMeUpScotty.

.PARAMETER TenantId
    Optional. The Entra ID tenant ID. If omitted, uses the signed-in user's tenant.

.PARAMETER CertificateValidityYears
    How long the certificate should be valid. Default: 2 years.

.EXAMPLE
    .\Setup-BeamMeUpScotty.ps1
    .\Setup-BeamMeUpScotty.ps1 -TenantId "contoso.onmicrosoft.com"
#>
[CmdletBinding()]
param(
    [string]$TenantId,
    [int]$CertificateValidityYears = 2
)

$ErrorActionPreference = 'Stop'

# Connect to Graph
Write-Host "Signing in to Microsoft Graph..." -ForegroundColor Cyan
$scopes = @(
    "Application.ReadWrite.All",
    "AppRoleAssignment.ReadWrite.All"
)
if ($TenantId) {
    Connect-MgGraph -Scopes $scopes -TenantId $TenantId
} else {
    Connect-MgGraph -Scopes $scopes
}

$context = Get-MgContext
$resolvedTenantId = $context.TenantId
Write-Host "Connected to tenant: $resolvedTenantId" -ForegroundColor Green

# Generate self-signed certificate
Write-Host "Generating self-signed certificate..." -ForegroundColor Cyan
$certSubject = "CN=BeamMeUpScotty-$env:COMPUTERNAME"
$cert = New-SelfSignedCertificate `
    -Subject $certSubject `
    -CertStoreLocation "Cert:\CurrentUser\My" `
    -KeyExportPolicy Exportable `
    -KeySpec Signature `
    -KeyLength 2048 `
    -KeyAlgorithm RSA `
    -HashAlgorithm SHA256 `
    -NotAfter (Get-Date).AddYears($CertificateValidityYears)

Write-Host "Certificate thumbprint: $($cert.Thumbprint)" -ForegroundColor Green

# Create app registration
Write-Host "Creating app registration..." -ForegroundColor Cyan
$appName = "Autopilot Hash Uploader - $env:COMPUTERNAME"

$graphResourceId = "00000003-0000-0000-c000-000000000000"
$deviceMgmtRoleId = "78145de6-330d-4a04-be18-7f2b0a4e3362"

$requiredAccess = @{
    ResourceAppId = $graphResourceId
    ResourceAccess = @(
        @{
            Id   = $deviceMgmtRoleId
            Type = "Role"
        }
    )
}

# Export cert public key for app registration
$certBytes = $cert.GetRawCertData()
$keyCredential = @{
    DisplayName  = "BeamMeUpScotty Certificate"
    Type         = "AsymmetricX509Cert"
    Usage        = "Verify"
    Key          = $certBytes
    StartDateTime = $cert.NotBefore
    EndDateTime  = $cert.NotAfter
}

$app = New-MgApplication `
    -DisplayName $appName `
    -SignInAudience "AzureADMyOrg" `
    -RequiredResourceAccess $requiredAccess `
    -KeyCredentials $keyCredential

Write-Host "App registration created: $($app.AppId)" -ForegroundColor Green

# Create service principal
Write-Host "Creating service principal..." -ForegroundColor Cyan
$sp = New-MgServicePrincipal -AppId $app.AppId

# Grant admin consent
Write-Host "Granting admin consent..." -ForegroundColor Cyan
$graphSp = Get-MgServicePrincipal -Filter "appId eq '$graphResourceId'" | Select-Object -First 1

New-MgServicePrincipalAppRoleAssignment `
    -ServicePrincipalId $sp.Id `
    -PrincipalId $sp.Id `
    -ResourceId $graphSp.Id `
    -AppRoleId $deviceMgmtRoleId

# Output configuration
$config = [PSCustomObject]@{
    TenantId              = $resolvedTenantId
    ClientId              = $app.AppId
    AppObjectId           = $app.Id
    CertificateThumbprint = $cert.Thumbprint
    CertificateExpiry     = $cert.NotAfter
    ConfiguredBy          = $context.Account
    ConfiguredAt          = (Get-Date -Format "o")
}

Write-Host "`n=== Configuration ===" -ForegroundColor Cyan
$config | Format-List

# Save config to JSON for the app to import
$configPath = Join-Path $env:LOCALAPPDATA "BeamMeUpScotty" "setup-config.json"
New-Item -ItemType Directory -Force -Path (Split-Path $configPath) | Out-Null
$config | ConvertTo-Json | Set-Content -Path $configPath -Encoding UTF8
Write-Host "Configuration saved to: $configPath" -ForegroundColor Green

Write-Host "`nSetup complete! You can now launch BeamMeUpScotty." -ForegroundColor Green

Disconnect-MgGraph
```

### Import in App

Optionally, add logic to `CredentialStore` to detect and import `setup-config.json` if it exists (one-time import on first launch after script setup).

## Acceptance Criteria

- [ ] Script placed in `scripts/Setup-BeamMeUpScotty.ps1`
- [ ] Script authenticates interactively via `Connect-MgGraph`
- [ ] Creates app registration with correct permissions
- [ ] Generates self-signed certificate and stores in CurrentUser
- [ ] Creates service principal and grants admin consent
- [ ] Outputs configuration to console and saves to JSON
- [ ] Script includes help (`Get-Help .\Setup-BeamMeUpScotty.ps1`)
- [ ] Works with PowerShell 7 and Windows PowerShell 5.1

## Estimated Effort

**Medium — 1 day**

Script itself plus testing across PS versions and tenants.

## Dependencies

- [certificate-auth.md](certificate-auth.md) — script should match the certificate-based auth approach
