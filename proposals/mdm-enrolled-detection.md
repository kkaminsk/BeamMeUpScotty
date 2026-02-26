# Proposal: MDM Enrollment Detection

## Summary

When hardware hash retrieval fails because the device is already MDM-enrolled, show a specific message ("This device is already enrolled in MDM") instead of a generic `HardwareHashException`.

## Current State

**File:** `Services/HardwareHashService.cs`

The PowerShell script tries to query `MDM_DevDetail_Ext01` and silently catches any error:
```powershell
try {
    $session = New-CimSession
    $devDetail = Get-CimInstance -CimSession $session -Namespace root/cimv2/mdm/dmmap `
        -Class MDM_DevDetail_Ext01 `
        -Filter "InstanceID='Ext' AND ParentID='./DevDetail'" -ErrorAction Stop
    $hash = $devDetail.DeviceHardwareData
} catch { }
```

All failures produce the same result: `$hash = $null`. The C# code then shows:
> "⚠️ Hardware hash unavailable — this device may not support Autopilot (Cloud PC, VM, or not running as admin)."

There's no distinction between:
1. Not running as admin (access denied)
2. Device already MDM-enrolled (different error)
3. WMI class not found (genuinely unsupported device)

## Proposed Change

Capture specific error information from PowerShell and map it to typed errors in C#.

## Implementation Details

### Modify: PowerShell script in HardwareHashService.cs

Replace the silent `catch { }` with error capture:

```powershell
$hash = $null
$hashError = $null
try {
    $session = New-CimSession
    $devDetail = Get-CimInstance -CimSession $session -Namespace root/cimv2/mdm/dmmap `
        -Class MDM_DevDetail_Ext01 `
        -Filter "InstanceID='Ext' AND ParentID='./DevDetail'" -ErrorAction Stop
    $hash = $devDetail.DeviceHardwareData
} catch {
    $hashError = $_.Exception.GetType().Name + ": " + $_.Exception.Message
}

# Check for MDM enrollment indicator
$mdmEnrolled = $false
try {
    $enrollments = Get-CimInstance -Namespace root/cimv2/mdm -Class MDM_MgmtAuthority -ErrorAction Stop
    if ($enrollments) { $mdmEnrolled = $true }
} catch { }

[PSCustomObject]@{
    SerialNumber  = $serial
    HardwareHash  = $hash
    ProductKeyID  = $pkid
    Manufacturer  = $cs.Manufacturer
    Model         = $cs.Model
    HashError     = $hashError
    IsMdmEnrolled = $mdmEnrolled
} | ConvertTo-Json
```

### New: Models/HardwareHashError.cs

```csharp
public enum HardwareHashErrorType
{
    None,
    AccessDenied,
    MdmEnrolled,
    ClassNotFound,
    Unknown
}
```

### Modify: Models/DeviceInfo.cs

Add optional error fields:
```csharp
public sealed record DeviceInfo(
    string SerialNumber,
    string? HardwareHash,
    string? ProductKeyID,
    string Manufacturer,
    string Model,
    string? HashError = null,
    bool IsMdmEnrolled = false);
```

### Modify: Services/HardwareHashService.cs

After deserialization, classify the error:

```csharp
public HardwareHashErrorType ClassifyError(DeviceInfo info)
{
    if (!string.IsNullOrWhiteSpace(info.HardwareHash))
        return HardwareHashErrorType.None;

    if (info.IsMdmEnrolled)
        return HardwareHashErrorType.MdmEnrolled;

    if (info.HashError?.Contains("Access denied", StringComparison.OrdinalIgnoreCase) == true
        || info.HashError?.Contains("UnauthorizedAccess", StringComparison.OrdinalIgnoreCase) == true)
        return HardwareHashErrorType.AccessDenied;

    if (info.HashError?.Contains("not found", StringComparison.OrdinalIgnoreCase) == true
        || info.HashError?.Contains("InvalidClass", StringComparison.OrdinalIgnoreCase) == true)
        return HardwareHashErrorType.ClassNotFound;

    return HardwareHashErrorType.Unknown;
}
```

### Modify: MainViewModel.cs

Use classified errors for specific messages:

```csharp
var info = await _hashService.GetHardwareHashAsync(ct);
DeviceInfo = info;

if (string.IsNullOrWhiteSpace(info.HardwareHash))
{
    var errorType = _hashService.ClassifyError(info);
    StatusMessage = errorType switch
    {
        HardwareHashErrorType.MdmEnrolled =>
            "ℹ️ This device is already enrolled in MDM. " +
            "It cannot be registered via Autopilot hash upload. " +
            "Use Autopilot device preparation or reset the device first.",
        HardwareHashErrorType.AccessDenied =>
            "⚠️ Access denied retrieving hardware hash. " +
            "Try running BeamMeUpScotty as Administrator.",
        HardwareHashErrorType.ClassNotFound =>
            "⚠️ Hardware hash unavailable — this device may not support Autopilot " +
            "(Cloud PC, VM, or unsupported hardware).",
        _ => "⚠️ Hardware hash unavailable. Check logs for details."
    };
}
```

## Acceptance Criteria

- [ ] MDM-enrolled devices show "This device is already enrolled in MDM"
- [ ] Access denied errors show "Run as Administrator" message
- [ ] WMI class not found shows "may not support Autopilot" message
- [ ] Unknown errors show generic message with log reference
- [ ] PowerShell script captures error type without breaking existing flow
- [ ] Device info (serial, model, manufacturer) still displayed even when hash fails
- [ ] `DeviceInfo` model includes optional error metadata

## Estimated Effort

**Medium — 1 day**

PowerShell script changes + error classification + UI messaging across 3-4 files.

## Dependencies

- Related to [elevation-check.md](elevation-check.md) — complementary error detection
- [structured-logging.md](structured-logging.md) — log the specific error details
