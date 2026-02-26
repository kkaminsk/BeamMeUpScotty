# Proposal 10: PowerShell Setup Script for App Registration

## Summary

Create a PowerShell script (`scripts/Setup-BeamMeUpScotty.ps1`) as an alternative to the GUI setup flow. Useful for IT admins who prefer scripted configuration, need to automate setup across multiple machines, or want to pre-provision the app registration.

## Current State

Setup is only available through the GUI (`SetupPage.xaml` / `SetupModel.cs`):
1. User clicks "Sign In"
2. MSAL interactive auth to get delegated token
3. `AppRegistrationService.CreateAppRegistrationAsync` creates app reg + secret
4. Credentials saved via DPAPI

There is no command-line or scriptable alternative.

## Proposed Change

Create `scripts/Setup-BeamMeUpScotty.ps1`:

```powershell
#Requires -Modules Microsoft.Graph.Applications, Microsoft.Graph.Identity.SignIns

<#
.SYNOPSIS
    Sets up the BeamMeUpScotty Entra ID app registration for Autopilot hash uploading.

.DESCRIPTION
    Creates an Entra ID app registration with DeviceManagementServiceConfig.ReadWrite.All
    permission, generates a self-signed certificate, attaches it to the app registration,
    grants admin consent, and saves the configuration locally.

.PARAMETER TenantId
    Optional. The Entra ID tenant ID. If not specified, uses the signed-in user's tenant.

.PARAMETER CertificateValidityYears
    How many years the certificate should be valid. Default: 2.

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

# --- 1. Authenticate interactively ---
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

# --- 2. Generate self-signed certificate ---
Write-Host "Generating self-signed certificate..." -ForegroundColor Cyan

$certSubject = "CN=BeamMeUpScotty-$env:COMPUTERNAME"
$notAfter = (Get-Date).AddYears($CertificateValidityYears)

$cert = New-SelfSignedCertificate `
    -Subject $certSubject `
    -CertStoreLocation "Cert:\CurrentUser\My" `
    -KeyExportPolicy Exportable `
    -KeySpec Signature `
    -KeyLength 2048 `
    -HashAlgorithm SHA256 `
    -NotAfter $notAfter

Write-Host "Certificate created: $($cert.Thumbprint)" -ForegroundColor Green

# --- 3. Create app registration ---
Write-Host "Creating app registration..." -ForegroundColor Cyan

$graphResourceId = "00000003-0000-0000-c000-000000000000"
$deviceMgmtRoleId = "78145de6-330d-4a04-be18-7f2b0a4e3362"

$appBody = @{
    displayName = "Autopilot Hash Uploader - $env:COMPUTERNAME"
    signInAudience = "AzureADMyOrg"
    requiredResourceAccess = @(
        @{
            resourceAppId = $graphResourceId
            resourceAccess = @(
                @{
                    id = $deviceMgmtRoleId
                    type = "Role"
                }
            )
        }
    )
    keyCredentials = @(
        @{
            displayName = "BeamMeUpScotty Certificate"
            type = "AsymmetricX509Cert"
            usage = "Verify"
            key = [Convert]::ToBase64String($cert.GetRawCertData())
            startDateTime = $cert.NotBefore.ToUniversalTime().ToString("o")
            endDateTime = $cert.NotAfter.ToUniversalTime().ToString("o")
        }
    )
}

$app = New-MgApplication -BodyParameter $appBody
Write-Host "App registration created: $($app.AppId)" -ForegroundColor Green

# --- 4. Create service principal ---
Write-Host "Creating service principal..." -ForegroundColor Cyan

$sp = New-MgServicePrincipal -AppId $app.AppId
Write-Host "Service principal created: $($sp.Id)" -ForegroundColor Green

# --- 5. Grant admin consent ---
Write-Host "Granting admin consent for DeviceManagementServiceConfig.ReadWrite.All..." -ForegroundColor Cyan

$graphSp = Get-MgServicePrincipal -Filter "appId eq '$graphResourceId'" | Select-Object -First 1

New-MgServicePrincipalAppRoleAssignment -ServicePrincipalId $sp.Id -BodyParameter @{
    principalId = $sp.Id
    resourceId  = $graphSp.Id
    appRoleId   = $deviceMgmtRoleId
}

Write-Host "Admin consent granted." -ForegroundColor Green

# --- 6. Save configuration ---
$configDir = Join-Path $env:LOCALAPPDATA "BeamMeUpScotty"
$configPath = Join-Path $configDir "config.json"

if (-not (Test-Path $configDir)) {
    New-Item -ItemType Directory -Path $configDir -Force | Out-Null
}

$config = @{
    TenantId             = $resolvedTenantId
    ClientId             = $app.AppId
    CertificateThumbprint = $cert.Thumbprint
    AppObjectId          = $app.Id
    ConfiguredBy         = $context.Account
    ConfiguredAt         = (Get-Date).ToUniversalTime().ToString("o")
    CertificateExpiry    = $cert.NotAfter.ToUniversalTime().ToString("o")
} | ConvertTo-Json -Depth 3

$config | Set-Content -Path $configPath -Encoding UTF8

Write-Host ""
Write-Host "========================================" -ForegroundColor Green
Write-Host " Setup Complete!" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green
Write-Host ""
Write-Host "Tenant ID:     $resolvedTenantId"
Write-Host "Client ID:     $($app.AppId)"
Write-Host "Thumbprint:    $($cert.Thumbprint)"
Write-Host "Cert Expires:  $($cert.NotAfter)"
Write-Host "Config saved:  $configPath"
Write-Host ""
Write-Host "You can now launch BeamMeUpScotty." -ForegroundColor Cyan

Disconnect-MgGraph
```

### File Location

```
BeamMeUpScotty/
├── scripts/
│   ├── Setup-BeamMeUpScotty.ps1
│   └── Generate-TestCert.ps1       (already exists)
```

## Acceptance Criteria

- [ ] Script authenticates interactively via Microsoft Graph PowerShell SDK
- [ ] Script creates Entra ID app registration with correct permissions
- [ ] Script generates self-signed certificate and stores in `CurrentUser\My`
- [ ] Script attaches certificate to app registration (not a client secret)
- [ ] Script creates service principal and grants admin consent
- [ ] Script saves config JSON to `%LOCALAPPDATA%\BeamMeUpScotty\config.json`
- [ ] Config format is compatible with what the app reads (same `StoredCredentials` shape)
- [ ] Script works with explicit `-TenantId` parameter
- [ ] Script works without `-TenantId` (auto-detects from signed-in user)
- [ ] Script provides clear success output with all relevant IDs
- [ ] Script has proper `#Requires` statement for Graph modules
- [ ] Script has comment-based help (`Get-Help .\Setup-BeamMeUpScotty.ps1`)

## Estimated Effort

**Medium — 1 day**

The logic mirrors `AppRegistrationService.cs` but in PowerShell. Main work is testing the Graph PowerShell SDK calls.

## Dependencies

- **Related**: Proposal 03 (certificate auth) — config format must match
- Script should be updated if proposal 03 changes the config schema
