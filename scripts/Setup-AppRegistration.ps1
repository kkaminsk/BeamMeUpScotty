#Requires -Modules Microsoft.Graph.Applications, Microsoft.Graph.Identity.DirectoryManagement

<#
.SYNOPSIS
    Creates an Azure AD app registration with certificate authentication for BeamMeUpScotty.

.DESCRIPTION
    This script performs interactive authentication, creates an app registration with a
    self-signed certificate, and grants admin consent for the DeviceManagementServiceConfig.ReadWrite.All
    application permission needed to upload Autopilot hardware hashes.

.PARAMETER TenantId
    Optional. The Azure AD tenant ID or domain (e.g., contoso.onmicrosoft.com).
    If not specified, uses the tenant of the signed-in user.

.PARAMETER CertificateValidityYears
    Optional. Number of years the certificate is valid. Default: 2.

.EXAMPLE
    .\Setup-AppRegistration.ps1
    .\Setup-AppRegistration.ps1 -TenantId "contoso.onmicrosoft.com"
#>

[CmdletBinding()]
param(
    [Parameter()]
    [string]$TenantId,

    [Parameter()]
    [int]$CertificateValidityYears = 2
)

$ErrorActionPreference = 'Stop'

Write-Host "=== BeamMeUpScotty - App Registration Setup ===" -ForegroundColor Cyan
Write-Host ""

# Connect to Microsoft Graph
Write-Host "Signing in to Microsoft Graph..." -ForegroundColor Yellow
$scopes = @(
    "Application.ReadWrite.All",
    "AppRoleAssignment.ReadWrite.All"
)

$connectParams = @{
    Scopes = $scopes
}
if ($TenantId) {
    $connectParams.TenantId = $TenantId
}

Connect-MgGraph @connectParams
$context = Get-MgContext
Write-Host "Signed in as: $($context.Account)" -ForegroundColor Green
Write-Host "Tenant: $($context.TenantId)" -ForegroundColor Green
Write-Host ""

# Generate self-signed certificate
Write-Host "Generating self-signed certificate..." -ForegroundColor Yellow
$certName = "BeamMeUpScotty-$env:COMPUTERNAME"
$cert = New-SelfSignedCertificate `
    -Subject "CN=$certName" `
    -CertStoreLocation "Cert:\CurrentUser\My" `
    -KeyExportPolicy Exportable `
    -KeySpec Signature `
    -KeyLength 2048 `
    -KeyAlgorithm RSA `
    -HashAlgorithm SHA256 `
    -NotAfter (Get-Date).AddYears($CertificateValidityYears)

Write-Host "Certificate created:" -ForegroundColor Green
Write-Host "  Subject: $($cert.Subject)"
Write-Host "  Thumbprint: $($cert.Thumbprint)"
Write-Host "  Expires: $($cert.NotAfter)"
Write-Host ""

# Create app registration
Write-Host "Creating app registration..." -ForegroundColor Yellow
$graphResourceAppId = "00000003-0000-0000-c000-000000000000"
$deviceMgmtRoleId = "78145de6-330d-4a04-be18-7f2b0a4e3362"

$certBytes = $cert.GetRawCertData()
$certBase64 = [Convert]::ToBase64String($certBytes)

$appParams = @{
    DisplayName = "Autopilot Hash Uploader - $env:COMPUTERNAME"
    SignInAudience = "AzureADMyOrg"
    RequiredResourceAccess = @(
        @{
            ResourceAppId = $graphResourceAppId
            ResourceAccess = @(
                @{
                    Id = $deviceMgmtRoleId
                    Type = "Role"
                }
            )
        }
    )
    KeyCredentials = @(
        @{
            DisplayName = "BeamMeUpScotty Certificate"
            Type = "AsymmetricX509Cert"
            Usage = "Verify"
            Key = $certBytes
            StartDateTime = $cert.NotBefore.ToUniversalTime()
            EndDateTime = $cert.NotAfter.ToUniversalTime()
        }
    )
}

$app = New-MgApplication @appParams
Write-Host "App registration created:" -ForegroundColor Green
Write-Host "  Application ID: $($app.AppId)"
Write-Host "  Object ID: $($app.Id)"
Write-Host ""

# Create service principal
Write-Host "Creating service principal..." -ForegroundColor Yellow
$sp = New-MgServicePrincipal -AppId $app.AppId
Write-Host "Service principal created: $($sp.Id)" -ForegroundColor Green
Write-Host ""

# Grant admin consent
Write-Host "Granting admin consent for DeviceManagementServiceConfig.ReadWrite.All..." -ForegroundColor Yellow
$graphSp = Get-MgServicePrincipal -Filter "appId eq '$graphResourceAppId'" | Select-Object -First 1

$roleAssignment = @{
    PrincipalId = $sp.Id
    ResourceId = $graphSp.Id
    AppRoleId = $deviceMgmtRoleId
}

New-MgServicePrincipalAppRoleAssignment -ServicePrincipalId $sp.Id -BodyParameter $roleAssignment | Out-Null
Write-Host "Admin consent granted!" -ForegroundColor Green
Write-Host ""

# Summary
$resolvedTenantId = $context.TenantId
Write-Host "=== Setup Complete ===" -ForegroundColor Cyan
Write-Host ""
Write-Host "Configuration Details:" -ForegroundColor White
Write-Host "  Tenant ID:              $resolvedTenantId"
Write-Host "  Client ID:              $($app.AppId)"
Write-Host "  Certificate Thumbprint: $($cert.Thumbprint)"
Write-Host "  Certificate Expiry:     $($cert.NotAfter)"
Write-Host "  App Object ID:          $($app.Id)"
Write-Host ""
Write-Host "The certificate has been installed in your CurrentUser certificate store." -ForegroundColor Yellow
Write-Host "The app is ready for use with BeamMeUpScotty." -ForegroundColor Green

# Disconnect
Disconnect-MgGraph | Out-Null
