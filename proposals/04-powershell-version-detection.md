# Proposal 04: PowerShell 7 Detection with Fallback

## Summary

Use PowerShell 7 (`pwsh.exe`) when available, falling back to Windows PowerShell 5.1 (`powershell.exe`). PowerShell 7 is faster, actively maintained, and handles CIM cmdlets better on modern Windows.

## Current State

`Services/HardwareHashService.cs` hardcodes `powershell.exe`:

```csharp
StartInfo = new ProcessStartInfo
{
    FileName = "powershell.exe",
    Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{tempScript}\"",
    // ...
}
```

## Proposed Change

Add a method to detect the best available PowerShell and use it:

```csharp
public sealed class HardwareHashService : IHardwareHashService
{
    private static readonly Lazy<string> PowerShellPath = new(DetectPowerShell);

    private static string DetectPowerShell()
    {
        // Check for pwsh.exe (PowerShell 7+) in PATH
        try
        {
            var process = Process.Start(new ProcessStartInfo
            {
                FileName = "pwsh.exe",
                Arguments = "-NoProfile -NonInteractive -Command \"exit 0\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            });
            process?.WaitForExit(5000);
            if (process?.ExitCode == 0)
                return "pwsh.exe";
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // pwsh.exe not found in PATH
        }

        // Fallback to Windows PowerShell 5.1
        return "powershell.exe";
    }

    public async Task<DeviceInfo> GetHardwareHashAsync(CancellationToken ct = default)
    {
        // ... existing script content ...

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = PowerShellPath.Value,  // was: "powershell.exe"
                Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{tempScript}\"",
                // ...
            }
        };
        // ... rest unchanged ...
    }
}
```

The `Lazy<string>` ensures detection runs only once per app session.

## Files to Modify

| File | Change |
|---|---|
| `Services/HardwareHashService.cs` | Add `DetectPowerShell()`, use `PowerShellPath.Value` |

## Acceptance Criteria

- [ ] When `pwsh.exe` is in PATH, it is used for hardware hash retrieval
- [ ] When `pwsh.exe` is not available, `powershell.exe` is used
- [ ] Detection runs only once (cached via `Lazy<string>`)
- [ ] Detection does not noticeably delay app startup (5s timeout on check)
- [ ] Hardware hash retrieval works identically with both PowerShell versions
- [ ] No user-visible change when both versions produce the same output

## Estimated Effort

**Small — 2-4 hours**

Single file change with straightforward logic.

## Dependencies

- None
