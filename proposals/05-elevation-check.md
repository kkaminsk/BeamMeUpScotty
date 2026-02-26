# Proposal 05: Admin Elevation Check and MDM Enrollment Detection

## Summary

Add explicit admin elevation checking at startup and distinguish between "not admin" and "device already MDM-enrolled" error states during hardware hash retrieval, providing clear user messages for each scenario.

## Current State

`HardwareHashService.cs` runs a PowerShell script that silently swallows errors:

```powershell
try {
    $session = New-CimSession
    $devDetail = Get-CimInstance -CimSession $session -Namespace root/cimv2/mdm/dmmap `
        -Class MDM_DevDetail_Ext01 -Filter "InstanceID='Ext' AND ParentID='./DevDetail'" -ErrorAction Stop
    $hash = $devDetail.DeviceHardwareData
} catch { }
```

When the hash is null, `MainModel.cs` shows a generic message:
```
"⚠️ Hardware hash unavailable — this device may not support Autopilot (Cloud PC, VM, or not running as admin)."
```

There's no differentiation between:
1. Not running as admin → needs elevation
2. Device is MDM-enrolled → already managed, can't re-register
3. WMI class not found → VMs, Cloud PCs, unsupported hardware

## Proposed Change

### 1. Add Elevation Check Utility

Create `Services/ElevationHelper.cs`:

```csharp
using System.Security.Principal;

namespace BeamMeUpScotty.Services;

public static class ElevationHelper
{
    public static bool IsRunningAsAdmin()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}
```

### 2. Update PowerShell Script for Error Classification

In `HardwareHashService.cs`, update the script to return structured error info:

```powershell
$serial = (Get-CimInstance -Class Win32_BIOS).SerialNumber
$cs = Get-CimInstance -Class Win32_ComputerSystem
$hash = $null
$pkid = $null
$errorType = $null
$errorMessage = $null

try {
    $session = New-CimSession
    $devDetail = Get-CimInstance -CimSession $session -Namespace root/cimv2/mdm/dmmap `
        -Class MDM_DevDetail_Ext01 `
        -Filter "InstanceID='Ext' AND ParentID='./DevDetail'" -ErrorAction Stop
    $hash = $devDetail.DeviceHardwareData
} catch {
    $errorMessage = $_.Exception.Message
    if ($errorMessage -match 'access denied|not have permission') {
        $errorType = 'AccessDenied'
    } elseif ($errorMessage -match 'not found|invalid class|invalid namespace') {
        $errorType = 'ClassNotFound'
    } elseif ($errorMessage -match 'MDM_DevDetail') {
        $errorType = 'MdmEnrolled'
    } else {
        $errorType = 'Unknown'
    }
}

try {
    $os = Get-CimInstance -Class SoftwareLicensingService -ErrorAction Stop
    $pkid = $os.OA3xOriginalProductKeyID
} catch { }

[PSCustomObject]@{
    SerialNumber = $serial
    HardwareHash = $hash
    ProductKeyID = $pkid
    Manufacturer = $cs.Manufacturer
    Model        = $cs.Model
    ErrorType    = $errorType
    ErrorMessage = $errorMessage
} | ConvertTo-Json
```

### 3. Update DeviceInfo Model

```csharp
public sealed record DeviceInfo(
    string SerialNumber,
    string? HardwareHash,
    string? ProductKeyID,
    string Manufacturer,
    string Model,
    string? ErrorType = null,      // new
    string? ErrorMessage = null);   // new
```

### 4. Add Error Classification in HardwareHashService

```csharp
public enum HashRetrievalError
{
    None,
    AccessDenied,       // Not running as admin
    MdmEnrolled,        // Device already MDM-managed
    ClassNotFound,      // VM, Cloud PC, unsupported hardware
    Unknown
}

public sealed class HardwareHashResult
{
    public DeviceInfo? DeviceInfo { get; init; }
    public HashRetrievalError Error { get; init; }
    public string? ErrorDetail { get; init; }
}
```

Update the service to return `HardwareHashResult` and map `ErrorType` from PowerShell output.

### 5. Update MainViewModel with Specific Messages

```csharp
var result = await _hashService.GetHardwareHashAsync(ct);

if (result.Error != HashRetrievalError.None)
{
    StatusMessage = result.Error switch
    {
        HashRetrievalError.AccessDenied =>
            "🔒 Administrator privileges required to retrieve the hardware hash. " +
            "Please right-click the app and select 'Run as administrator'.",
        HashRetrievalError.MdmEnrolled =>
            "ℹ️ This device is already enrolled in MDM management. " +
            "It cannot be registered for Autopilot while actively managed.",
        HashRetrievalError.ClassNotFound =>
            "⚠️ Hardware hash not available on this device. " +
            "Virtual machines, Cloud PCs, and some hardware do not support Autopilot registration.",
        _ => $"⚠️ Unable to retrieve hardware hash: {result.ErrorDetail}"
    };
}
```

### 6. Optional: Startup Check

In `App.xaml.cs` or `MainWindow`, show a non-blocking info bar if not admin:

```csharp
if (!ElevationHelper.IsRunningAsAdmin())
{
    // Show InfoBar: "Running without admin privileges. Some features may be limited."
}
```

This is informational only — don't block the app since device info (serial, model) can still be retrieved without admin.

## Files to Modify

| File | Change |
|---|---|
| `Services/ElevationHelper.cs` | **New** — admin check utility |
| `Services/HardwareHashService.cs` | Update PS script with error classification, return structured result |
| `Services/IHardwareHashService.cs` | Update return type to `HardwareHashResult` |
| `Models/DeviceInfo.cs` | Add `ErrorType`, `ErrorMessage` fields |
| `Presentation/MainModel.cs` (or `MainViewModel.cs`) | Specific error messages per error type |
| `Presentation/MainPage.xaml` | Optional InfoBar for non-admin warning |
| `App.xaml.cs` or `MainWindow.xaml` | Optional startup elevation check |

## Acceptance Criteria

- [ ] When not running as admin and hash retrieval fails due to access, shows "Run as administrator" message
- [ ] When device is MDM-enrolled, shows "already enrolled in MDM" message
- [ ] When WMI class not found (VM/Cloud PC), shows "not available on this device" message
- [ ] Device info (serial, manufacturer, model) still displays even when hash is unavailable
- [ ] App does not crash or block on non-admin — it's informational
- [ ] Error types are correctly classified from PowerShell error output
- [ ] Unknown errors still display with their detail message

## Estimated Effort

**Medium — 1-2 days**

Main work is the PowerShell error classification and testing on different device types.

## Dependencies

- **Related**: Proposal 12 (MDM detection — this proposal covers the basic case, proposal 12 goes deeper)
