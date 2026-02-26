# Proposal: Winget Distribution & Sideload

## Summary

Target the Windows Package Manager (winget) repository for distribution and document the sideload process. Auto-update is out of scope (roadmap item). A code signing certificate already exists.

## Current State

No distribution mechanism. The app builds via publish profiles (`win-x64.pubxml`, `win-arm64.pubxml`) but there's no packaging, manifest, or documented install process.

## Proposed Change

1. Create winget manifest files for community repository submission
2. Document sideload process for direct distribution
3. Set up a repeatable packaging workflow

## Implementation Details

### Winget Manifest Files

Create `winget/` directory with manifest files following [winget-pkgs schema](https://github.com/microsoft/winget-pkgs/tree/master/doc/manifest/schema/1.6.0):

**winget/BigHatGroup.BeamMeUpScotty.yaml** (version manifest):
```yaml
PackageIdentifier: BigHatGroup.BeamMeUpScotty
PackageVersion: 1.0.0
DefaultLocale: en-US
ManifestType: version
ManifestVersion: 1.6.0
```

**winget/BigHatGroup.BeamMeUpScotty.locale.en-US.yaml**:
```yaml
PackageIdentifier: BigHatGroup.BeamMeUpScotty
PackageVersion: 1.0.0
PackageLocale: en-US
Publisher: Big Hat Group
PackageName: Beam Me Up, Scotty!
License: MIT
ShortDescription: Windows Autopilot Hardware Hash Uploader
Description: >-
  Retrieves hardware hash data from Windows devices and uploads it to
  Microsoft Intune for Autopilot registration. Supports group tags,
  offline JSON export, and certificate-based authentication.
Tags:
  - autopilot
  - intune
  - hardware-hash
  - endpoint-management
ManifestType: defaultLocale
ManifestVersion: 1.6.0
```

**winget/BigHatGroup.BeamMeUpScotty.installer.yaml**:
```yaml
PackageIdentifier: BigHatGroup.BeamMeUpScotty
PackageVersion: 1.0.0
InstallerType: exe  # or zip
ElevationRequirement: elevationRequired  # for hardware hash access
Installers:
  - Architecture: x64
    InstallerUrl: https://github.com/BigHatGroup/BeamMeUpScotty/releases/download/v1.0.0/BeamMeUpScotty-win-x64.exe
    InstallerSha256: <sha256>
  - Architecture: arm64
    InstallerUrl: https://github.com/BigHatGroup/BeamMeUpScotty/releases/download/v1.0.0/BeamMeUpScotty-win-arm64.exe
    InstallerSha256: <sha256>
ManifestType: installer
ManifestVersion: 1.6.0
```

### Sideload Documentation

Create `docs/installation.md`:

```markdown
# Installation

## Option 1: Winget (Recommended)
winget install BigHatGroup.BeamMeUpScotty

## Option 2: Direct Download
1. Download the latest release from GitHub Releases
2. Choose `BeamMeUpScotty-win-x64.exe` or `BeamMeUpScotty-win-arm64.exe`
3. Run the executable — no installation required (portable)
4. Windows SmartScreen may prompt — click "More info" → "Run anyway"

## Code Signing
The executable is signed with [certificate details].
```

### Build & Package Script

Create `scripts/Build-Release.ps1`:
```powershell
param([string]$Version = "1.0.0")

$publishDir = "publish"

# Build for each architecture
foreach ($rid in @("win-x64", "win-arm64")) {
    dotnet publish BeamMeUpScotty/BeamMeUpScotty.csproj `
        -c Release `
        -r $rid `
        --self-contained `
        -p:PublishSingleFile=true `
        -o "$publishDir/$rid"

    # Sign the executable
    # signtool sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 "$publishDir/$rid/BeamMeUpScotty.exe"
}
```

### Single-File Publish

Update publish profiles to produce single-file executables:
```xml
<PropertyGroup>
  <PublishSingleFile>true</PublishSingleFile>
  <SelfContained>true</SelfContained>
  <IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>
</PropertyGroup>
```

## Acceptance Criteria

- [ ] Winget manifest files created and validated with `winget validate`
- [ ] Sideload documentation written
- [ ] Build script produces signed single-file executables for x64 and arm64
- [ ] Executables run without .NET runtime pre-installed (self-contained)
- [ ] Code signing applied to executables
- [ ] SHA256 hashes generated for winget manifests
- [ ] No auto-update mechanism (documented as future roadmap)

## Estimated Effort

**Medium — 1-2 days**

Manifest creation, build scripting, signing, and documentation.

## Dependencies

- [migrate-to-winui3.md](migrate-to-winui3.md) — packaging depends on final project structure
- Code signing certificate (already exists)
