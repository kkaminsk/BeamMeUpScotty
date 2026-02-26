# Proposal 12: Enhanced MDM Enrollment Detection

## Summary

When hardware hash retrieval fails because the device is already MDM-enrolled, detect the specific error condition and show "This device is already enrolled in MDM management" instead of a generic `HardwareHashException`. This extends proposal 05 with deeper error mapping from the PowerShell script.

## Current State

The PowerShell script in `HardwareHashService.cs` queries `MDM_DevDetail_Ext01` and catches all errors generically:

```powershell
try {
    $session = New-CimSession
    $devDetail = Get-CimInstance -CimSession $session -Namespace root/cimv2/mdm/dmmap `
        -Class MDM_DevDetail_Ext01 -Filter "InstanceID='Ext' AND ParentID='./DevDetail'" -ErrorAction Stop
    $hash = $devDetail.DeviceHardwareData
} catch { }
```

When this fails, `$hash` is `$null` and the user sees a vague message about the hash being unavailable.

**Key insight**: On MDM-enrolled devices, the `MDM_DevDetail_Ext01` class exists but may return different data or behave differently. The distinction isn't simply "class not found" — it's that the device is actively managed and the hash may already be in Intune.

## Proposed Change

### 1. Enhanced PowerShell Error Detection

Update the script in `HardwareHashService.cs` to probe MDM enrollment status directly:

```powershell
$serial = (Get-CimInstance -Class Win32_BIOS).SerialNumber
$cs = Get-CimInstance -Class Win32_ComputerSystem
$hash = $null
$pkid = $null
$errorType = $null
$errorMessage = $null
$isMdmEnrolled = $false

# Check MDM enrollment status first
try {
    $mdmInfo = Get-CimInstance -Namespace root/cimv2/mdm -Class MDM_MgmtAuthority -ErrorAction Stop
    if ($mdmInfo) {
        $isMdmEnrolled = $true
    }
} catch {
    # MDM namespace might not exist — not enrolled
}

# Also check registry for enrollment
if (-not $isMdmEnrolled) {
    $enrollmentPath = 'HKLM:\SOFTWARE\Microsoft\Enrollments'
    if (Test-Path $enrollmentPath) {
        $enrollments = Get-ChildItem $enrollmentPath -ErrorAction SilentlyContinue |
            Where-Object { $_.GetValue('ProviderId') -ne $null }
        if ($enrollments) {
            $isMdmEnrolled = $true
        }
    }
}

# Retrieve hardware hash
try {
    $session = New-CimSession
    $devDetail = Get-CimInstance -CimSession $session -Namespace root/cimv2/mdm/dmmap `
        -Class MDM_DevDetail_Ext01 `
        -Filter "InstanceID='Ext' AND ParentID='./DevDetail'" -ErrorAction Stop
    $hash = $devDetail.DeviceHardwareData
} catch {
    $errorMessage = $_.Exception.Message

    if ($isMdmEnrolled) {
        $errorType = 'MdmEnrolled'
    } elseif ($errorMessage -match 'access is denied|not have permission|0x80070005') {
        $errorType = 'AccessDenied'
    } elseif ($errorMessage -match 'invalid class|invalid namespace|not found|0x80041010') {
        $errorType = 'ClassNotFound'
    } else {
        $errorType = 'Unknown'
    }
}

# If hash is null but device is MDM enrolled, flag it even without an exception
if (-not $hash -and $isMdmEnrolled -and -not $errorType) {
    $errorType = 'MdmEnrolled'
    $errorMessage = 'Device is MDM-enrolled; hardware hash may already be registered.'
}

try {
    $os = Get-CimInstance -Class SoftwareLicensingService -ErrorAction Stop
    $pkid = $os.OA3xOriginalProductKeyID
} catch { }

[PSCustomObject]@{
    SerialNumber  = $serial
    HardwareHash  = $hash
    ProductKeyID  = $pkid
    Manufacturer  = $cs.Manufacturer
    Model         = $cs.Model
    ErrorType     = $errorType
    ErrorMessage  = $errorMessage
    IsMdmEnrolled = $isMdmEnrolled
} | ConvertTo-Json
```

### 2. Update HardwareHashService Error Handling

```csharp
public async Task<HardwareHashResult> GetHardwareHashAsync(CancellationToken ct = default)
{
    // ... run script, parse JSON ...

    var errorType = parsed.ErrorType switch
    {
        "AccessDenied" => HashRetrievalError.AccessDenied,
        "MdmEnrolled" => HashRetrievalError.MdmEnrolled,
        "ClassNotFound" => HashRetrievalError.ClassNotFound,
        _ when parsed.ErrorType is not null => HashRetrievalError.Unknown,
        _ => HashRetrievalError.None
    };

    return new HardwareHashResult
    {
        DeviceInfo = new DeviceInfo(
            parsed.SerialNumber, parsed.HardwareHash, parsed.ProductKeyID,
            parsed.Manufacturer, parsed.Model),
        Error = errorType,
        ErrorDetail = parsed.ErrorMessage,
        IsMdmEnrolled = parsed.IsMdmEnrolled
    };
}
```

### 3. UI Messages

In `MainViewModel`:

```csharp
if (result.Error == HashRetrievalError.MdmEnrolled)
{
    StatusMessage = "ℹ️ This device is already enrolled in MDM management. " +
        "The hardware hash may already be registered in Intune. " +
        "Check your Autopilot devices list before attempting manual registration.";
}
```

If the hash IS still available despite MDM enrollment (some scenarios), allow the upload but show an informational notice.

## Files to Modify

| File | Change |
|---|---|
| `Services/HardwareHashService.cs` | Enhanced PS script with MDM detection, error mapping |
| `Services/IHardwareHashService.cs` | Return type update (if not already done in proposal 05) |
| `Models/DeviceInfo.cs` | Add `IsMdmEnrolled` field (optional) |
| `Presentation/MainModel.cs` (or `MainViewModel`) | MDM-specific user message |

## Acceptance Criteria

- [ ] MDM enrollment detected via CIM `MDM_MgmtAuthority` class
- [ ] MDM enrollment also checked via registry (`HKLM\SOFTWARE\Microsoft\Enrollments`)
- [ ] When MDM-enrolled and hash unavailable, shows "already enrolled in MDM" message
- [ ] When MDM-enrolled but hash IS available, shows info notice but allows upload
- [ ] Access denied errors still correctly identified (not confused with MDM)
- [ ] WMI class-not-found errors still correctly identified (VMs, Cloud PCs)
- [ ] Device info (serial, model, manufacturer) still displayed regardless of error
- [ ] Error type is included in structured logging output (proposal 08)

## Estimated Effort

**Medium — 1-2 days**

Main effort is testing on actual MDM-enrolled vs non-enrolled devices and tuning the error detection heuristics.

## Dependencies

- **Extends**: Proposal 05 (elevation check) — shares the error classification model
- **Related**: Proposal 08 (logging) — error types should be logged
- Can be implemented as part of proposal 05 or separately
