# Proposal: PowerShell Version Detection

## Summary

Use PowerShell 7 (`pwsh.exe`) when available, falling back to Windows PowerShell 5.1 (`powershell.exe`). PS7 is faster, more reliable, and increasingly the expected runtime.

## Current State

**File:** `Services/HardwareHashService.cs`

Hardcodes `powershell.exe`:
```csharp
StartInfo = new ProcessStartInfo
{
    FileName = "powershell.exe",
    Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{tempScript}\"",
    // ...
}
```

## Proposed Change

Add a helper method to detect `pwsh.exe` in PATH, fall back to `powershell.exe`.

## Implementation Details

### Modify: Services/HardwareHashService.cs

```csharp
private static string GetPowerShellPath()
{
    // Check for PowerShell 7+ first
    var pathDirs = Environment.GetEnvironmentVariable("PATH")?.Split(Path.PathSeparator) ?? [];
    foreach (var dir in pathDirs)
    {
        var pwshPath = Path.Combine(dir, "pwsh.exe");
        if (File.Exists(pwshPath))
            return pwshPath;
    }

    // Fall back to Windows PowerShell 5.1
    return "powershell.exe";
}
```

Then in `GetHardwareHashAsync`:
```csharp
StartInfo = new ProcessStartInfo
{
    FileName = GetPowerShellPath(),
    // ... rest unchanged
}
```

### Optional Enhancement

Log which PowerShell version was used (once structured logging is added):
```csharp
var psPath = GetPowerShellPath();
_logger.LogInformation("Using PowerShell: {PowerShellPath}", psPath);
```

## Acceptance Criteria

- [ ] When `pwsh.exe` is in PATH, it is used instead of `powershell.exe`
- [ ] When `pwsh.exe` is NOT in PATH, `powershell.exe` is used as fallback
- [ ] Hardware hash retrieval works identically with both PS versions
- [ ] No behavior change on machines with only Windows PowerShell 5.1

## Estimated Effort

**Small — 30 minutes**

Single file change, ~15 lines of new code.

## Dependencies

- None
