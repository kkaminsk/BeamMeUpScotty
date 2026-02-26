# Proposal: Admin Elevation Check

## Summary

Add an explicit administrator elevation check with clear user messaging. When the app is not running as admin and hardware hash retrieval fails due to access restrictions, show a specific actionable message instead of a generic error.

## Current State

**File:** `Services/HardwareHashService.cs`

No elevation check. The PowerShell script silently fails to retrieve the hardware hash if not admin — `$hash` stays `$null` and the script returns `DeviceInfo` with an empty `HardwareHash`. The app then shows a generic "Hardware hash unavailable" message.

**File:** `Presentation/MainModel.cs`

Shows a vague message:
```csharp
if (string.IsNullOrWhiteSpace(info.HardwareHash))
{
    await StatusMessage.UpdateAsync(_ =>
        "⚠️ Hardware hash unavailable — this device may not support Autopilot " +
        "(Cloud PC, VM, or not running as admin). Device info shown for reference only.", ct);
}
```

## Proposed Change

1. Add a utility method to check admin elevation
2. When hardware hash is null/empty, determine WHY and show the right message
3. Distinguish between: not admin, MDM-enrolled device (see `mdm-enrolled-detection.md`), and genuinely unsupported

## Implementation Details

### New: Helpers/ElevationHelper.cs

```csharp
using System.Security.Principal;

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

### Modify: Presentation/MainViewModel.cs (post-migration name)

Update the `GetHardwareInfo` command to provide better messaging:

```csharp
var info = await _hashService.GetHardwareHashAsync(ct);
DeviceInfo = info;

if (string.IsNullOrWhiteSpace(info.HardwareHash))
{
    if (!ElevationHelper.IsRunningAsAdmin())
    {
        StatusMessage = "⚠️ Hardware hash unavailable. Try running BeamMeUpScotty as Administrator " +
                        "(right-click → Run as administrator).";
    }
    else
    {
        StatusMessage = "⚠️ Hardware hash unavailable — this device may not support Autopilot " +
                        "(Cloud PC, VM, or virtual device).";
    }
}
```

### Optional: Startup Warning

In `App.xaml.cs` or the main page `OnNavigatedTo`, show a non-blocking info bar if not admin:

```csharp
if (!ElevationHelper.IsRunningAsAdmin())
{
    // Show an InfoBar: "Running without admin privileges. Some features may be limited."
}
```

This is informational only — the app should still work for viewing device info without admin.

## Acceptance Criteria

- [ ] `ElevationHelper.IsRunningAsAdmin()` correctly detects admin status
- [ ] When not admin AND hardware hash is empty, message mentions "Run as administrator"
- [ ] When IS admin AND hardware hash is empty, message mentions VM/Cloud PC
- [ ] App does NOT crash or block if not admin — it still shows available device info
- [ ] No UAC prompt is triggered by the check itself

## Estimated Effort

**Small — 1-2 hours**

New helper class + update messaging in one view model.

## Dependencies

- Related to [mdm-enrolled-detection.md](mdm-enrolled-detection.md) which adds more granular error detection
