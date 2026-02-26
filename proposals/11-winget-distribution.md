# Proposal 11: Winget Repository and Sideload Distribution

## Summary

Create Winget manifest files for publishing to the Windows Package Manager community repository and document the sideload process for organizations. Auto-update is out of scope (roadmap item). A code signing certificate exists.

## Current State

The app has publish profiles for `win-x64`, `win-x86`, and `win-arm64` in `Properties/PublishProfiles/`. There are no distribution manifests or packaging scripts. The app is built as an unpackaged WinUI 3 app (after proposal 01).

## Proposed Change

### 1. Winget Manifest Files

Create the standard Winget manifest structure in `winget/`:

#### `winget/BigHatGroup.BeamMeUpScotty.yaml` (singleton manifest)
```yaml
PackageIdentifier: BigHatGroup.BeamMeUpScotty
PackageVersion: 1.0.0
PackageLocale: en-US
Publisher: Big Hat Group
PublisherUrl: https://github.com/BigHatGroup/BeamMeUpScotty
PackageName: Beam Me Up, Scotty!
ShortDescription: Windows Autopilot Hardware Hash Uploader
Description: >-
  A WinUI 3 desktop application that retrieves the Windows Autopilot hardware hash
  from the current device and uploads it to Microsoft Intune via the Graph API.
  Supports certificate-based authentication, group tags, and JSON export for
  offline scenarios.
License: MIT
LicenseUrl: https://github.com/BigHatGroup/BeamMeUpScotty/blob/main/LICENSE
Tags:
  - autopilot
  - intune
  - hardware-hash
  - windows
  - endpoint-management
  - mdm
ManifestType: singleton
ManifestVersion: 1.6.0
Installers:
  - Architecture: x64
    InstallerType: zip
    InstallerUrl: https://github.com/BigHatGroup/BeamMeUpScotty/releases/download/v1.0.0/BeamMeUpScotty-win-x64.zip
    InstallerSha256: <SHA256_HASH>
    NestedInstallerType: portable
    NestedInstallerFiles:
      - RelativeFilePath: BeamMeUpScotty.exe
  - Architecture: x86
    InstallerType: zip
    InstallerUrl: https://github.com/BigHatGroup/BeamMeUpScotty/releases/download/v1.0.0/BeamMeUpScotty-win-x86.zip
    InstallerSha256: <SHA256_HASH>
    NestedInstallerType: portable
    NestedInstallerFiles:
      - RelativeFilePath: BeamMeUpScotty.exe
  - Architecture: arm64
    InstallerType: zip
    InstallerUrl: https://github.com/BigHatGroup/BeamMeUpScotty/releases/download/v1.0.0/BeamMeUpScotty-win-arm64.zip
    InstallerSha256: <SHA256_HASH>
    NestedInstallerType: portable
    NestedInstallerFiles:
      - RelativeFilePath: BeamMeUpScotty.exe
```

### 2. Build & Release Script

Create `scripts/Build-Release.ps1`:

```powershell
<#
.SYNOPSIS
    Builds release artifacts for all architectures and prepares winget manifests.
#>
param(
    [Parameter(Mandatory)]
    [string]$Version,

    [string]$Configuration = "Release",
    [string]$CertThumbprint  # Code signing certificate thumbprint
)

$rids = @("win-x64", "win-x86", "win-arm64")
$outputDir = Join-Path $PSScriptRoot ".." "artifacts"

if (Test-Path $outputDir) { Remove-Item $outputDir -Recurse -Force }
New-Item -ItemType Directory -Path $outputDir | Out-Null

foreach ($rid in $rids) {
    Write-Host "Building $rid..." -ForegroundColor Cyan

    dotnet publish "BeamMeUpScotty/BeamMeUpScotty.csproj" `
        -c $Configuration `
        -r $rid `
        --self-contained `
        -o "$outputDir/$rid"

    # Sign the executable if cert provided
    if ($CertThumbprint) {
        $exePath = Join-Path $outputDir $rid "BeamMeUpScotty.exe"
        signtool sign /sha1 $CertThumbprint /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 $exePath
    }

    # Create zip
    $zipName = "BeamMeUpScotty-$rid.zip"
    Compress-Archive -Path "$outputDir/$rid/*" -DestinationPath "$outputDir/$zipName"

    # Generate SHA256
    $hash = (Get-FileHash "$outputDir/$zipName" -Algorithm SHA256).Hash
    Write-Host "$zipName SHA256: $hash" -ForegroundColor Green
}

Write-Host "`nArtifacts ready in $outputDir" -ForegroundColor Green
```

### 3. Sideload Documentation

Create `docs/INSTALL.md`:

```markdown
# Installation Guide

## Option 1: Winget (recommended)

    winget install BigHatGroup.BeamMeUpScotty

## Option 2: Manual Download

1. Download the latest release for your architecture from
   [GitHub Releases](https://github.com/BigHatGroup/BeamMeUpScotty/releases)
2. Extract the ZIP to a folder (e.g., `C:\Tools\BeamMeUpScotty\`)
3. Run `BeamMeUpScotty.exe`

## Option 3: Enterprise Sideload

For deploying across your organization:

1. Download the ZIP artifact for your target architecture
2. Extract to a network share or deploy via Intune/SCCM
3. Run the setup script on each target machine:
       scripts\Setup-BeamMeUpScotty.ps1
4. Launch `BeamMeUpScotty.exe`

### Intune Deployment

Package as a Win32 app (.intunewin):
- Install command: `BeamMeUpScotty.exe` (portable, no installer)
- Detection rule: File exists `%LOCALAPPDATA%\BeamMeUpScotty\config.json`
- Or detection rule: File exists at install path `BeamMeUpScotty.exe`

## Prerequisites

- Windows 10 version 1809+ or Windows 11
- .NET 10 Runtime (included in self-contained builds)
- Windows App SDK Runtime 1.7+
- Administrator privileges (for hardware hash retrieval)
```

### File Structure

```
BeamMeUpScotty/
├── docs/
│   └── INSTALL.md
├── scripts/
│   ├── Build-Release.ps1
│   └── Setup-BeamMeUpScotty.ps1
├── winget/
│   └── BigHatGroup.BeamMeUpScotty.yaml
```

## Acceptance Criteria

- [ ] Winget manifest file follows community repository v1.6.0 schema
- [ ] Manifest includes x64, x86, and ARM64 installers
- [ ] Build script produces self-contained publish for all 3 architectures
- [ ] Build script creates signed ZIPs (when cert thumbprint provided)
- [ ] Build script outputs SHA256 hashes for manifest
- [ ] Installation documentation covers winget, manual, and enterprise sideload
- [ ] Intune Win32 deployment guidance documented
- [ ] Portable EXE runs without installation (no MSI/MSIX required)

## Estimated Effort

**Medium — 1-2 days**

Manifest creation is mechanical. Build script needs testing across architectures. Documentation is the bulk of the work.

## Dependencies

- **After**: Proposal 01 (WinUI 3 migration) — project structure determines build output
- **Related**: Code signing certificate must be available for signed builds
- Auto-update is explicitly out of scope (future roadmap)
