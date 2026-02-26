using System.Diagnostics;
using System.Security.Principal;
using System.Text.Json;
using BeamMeUpScotty.Models;

namespace BeamMeUpScotty.Services;

public sealed class HardwareHashException : Exception
{
    public string? ErrorCode { get; }
    public HardwareHashException(string message, string? errorCode = null) : base(message)
    {
        ErrorCode = errorCode;
    }
}

public sealed class HardwareHashService : IHardwareHashService
{
    private readonly ILogger<HardwareHashService> _logger;

    public HardwareHashService(ILogger<HardwareHashService> logger)
    {
        _logger = logger;
    }

    public async Task<DeviceInfo> GetHardwareHashAsync(CancellationToken ct = default)
    {
        var scriptContent = @"
$ErrorActionPreference = 'Stop'
$result = @{
    SerialNumber = $null
    HardwareHash = $null
    ProductKeyID = $null
    Manufacturer = $null
    Model = $null
    ErrorCode = $null
    ErrorMessage = $null
}

try {
    $serial = (Get-CimInstance -Class Win32_BIOS).SerialNumber
    $cs = Get-CimInstance -Class Win32_ComputerSystem
    $result.SerialNumber = $serial
    $result.Manufacturer = $cs.Manufacturer
    $result.Model = $cs.Model
} catch {
    $result.ErrorCode = 'WMI_QUERY_FAILED'
    $result.ErrorMessage = $_.Exception.Message
}

# Check MDM enrollment
$mdmEnrolled = $false
try {
    $mdmInfo = Get-ItemProperty -Path 'HKLM:\SOFTWARE\Microsoft\Enrollments\*' -Name 'UPN' -ErrorAction SilentlyContinue
    if ($mdmInfo) { $mdmEnrolled = $true }
} catch { }

try {
    $session = New-CimSession
    $devDetail = Get-CimInstance -CimSession $session -Namespace root/cimv2/mdm/dmmap -Class MDM_DevDetail_Ext01 -Filter ""InstanceID='Ext' AND ParentID='./DevDetail'"" -ErrorAction Stop
    $result.HardwareHash = $devDetail.DeviceHardwareData
} catch {
    if ($mdmEnrolled) {
        $result.ErrorCode = 'MDM_ENROLLED_HASH_BLOCKED'
        $result.ErrorMessage = 'This device is MDM-enrolled. The hardware hash cannot be retrieved while the device is managed by another MDM provider. Unenroll from the current MDM before retrieving the Autopilot hash.'
    } else {
        $result.ErrorCode = 'HASH_RETRIEVAL_FAILED'
        $result.ErrorMessage = $_.Exception.Message
    }
}

try {
    $os = Get-CimInstance -Class SoftwareLicensingService -ErrorAction Stop
    $result.ProductKeyID = $os.OA3xOriginalProductKeyID
} catch { }

$result | ConvertTo-Json
";

        var tempScript = Path.Combine(Path.GetTempPath(), $"bmups_{Guid.NewGuid():N}.ps1");
        try
        {
            await File.WriteAllTextAsync(tempScript, scriptContent, ct);

            // Proposal 4: Check for pwsh.exe first (PowerShell 7), fallback to powershell.exe (5.1)
            var psExecutable = FindPowerShell();
            _logger.LogInformation("Using PowerShell executable: {Executable}", psExecutable);

            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = psExecutable,
                    Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{tempScript}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            var output = await process.StandardOutput.ReadToEndAsync(ct);
            var error = await process.StandardError.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);

            if (process.ExitCode != 0)
            {
                _logger.LogError("PowerShell exited with code {Code}: {Error}", process.ExitCode, error);

                // Proposal 5: Elevation check
                if (!IsRunningAsAdmin())
                {
                    throw new HardwareHashException(
                        "Hardware hash retrieval failed. This may require running the application as Administrator. " +
                        "Right-click the app and select 'Run as administrator'.",
                        "ELEVATION_REQUIRED");
                }

                throw new HardwareHashException(
                    string.IsNullOrWhiteSpace(error) ? "PowerShell exited with an error" : error.Trim());
            }

            if (string.IsNullOrWhiteSpace(output))
                throw new HardwareHashException("No output from hardware info query");

            var result = JsonSerializer.Deserialize<HardwareHashResult>(output,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new HardwareHashException("Failed to parse hardware info response");

            // Check for structured errors from the script
            if (!string.IsNullOrEmpty(result.ErrorCode))
            {
                var userMessage = MapErrorToUserMessage(result.ErrorCode, result.ErrorMessage);
                _logger.LogWarning("Hardware hash script error: {Code} - {Message}", result.ErrorCode, result.ErrorMessage);

                if (result.ErrorCode == "WMI_QUERY_FAILED")
                    throw new HardwareHashException(userMessage, result.ErrorCode);

                // For non-fatal errors (hash unavailable but device info exists), return partial info
            }

            return new DeviceInfo(
                result.SerialNumber ?? "Unknown",
                result.HardwareHash ?? string.Empty,
                result.ProductKeyID ?? string.Empty,
                result.Manufacturer ?? "Unknown",
                result.Model ?? "Unknown");
        }
        finally
        {
            try { File.Delete(tempScript); } catch { }
        }
    }

    private static string FindPowerShell()
    {
        // Check for pwsh.exe (PowerShell 7+) first
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "pwsh.exe",
                Arguments = "-Version",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            p?.WaitForExit(3000);
            if (p?.ExitCode == 0)
                return "pwsh.exe";
        }
        catch { }

        // Fallback to Windows PowerShell 5.1
        return "powershell.exe";
    }

    private static bool IsRunningAsAdmin()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static string MapErrorToUserMessage(string errorCode, string? errorMessage)
    {
        return errorCode switch
        {
            "MDM_ENROLLED_HASH_BLOCKED" =>
                "⚠️ This device is currently enrolled in an MDM provider. " +
                "The hardware hash cannot be retrieved while the device is managed. " +
                "Please unenroll from the current MDM provider before attempting to retrieve the Autopilot hash.",
            "HASH_RETRIEVAL_FAILED" =>
                "⚠️ Unable to retrieve the hardware hash. This device may not support Autopilot " +
                "(e.g., Cloud PC, VM), or the app may need to run as Administrator.",
            "WMI_QUERY_FAILED" =>
                $"❌ Failed to query device information: {errorMessage}",
            "ELEVATION_REQUIRED" =>
                "⚠️ This operation requires administrator privileges. " +
                "Please restart the application as Administrator.",
            _ => $"⚠️ {errorMessage ?? "Unknown error"}"
        };
    }

    private sealed class HardwareHashResult
    {
        public string? SerialNumber { get; set; }
        public string? HardwareHash { get; set; }
        public string? ProductKeyID { get; set; }
        public string? Manufacturer { get; set; }
        public string? Model { get; set; }
        public string? ErrorCode { get; set; }
        public string? ErrorMessage { get; set; }
    }
}
