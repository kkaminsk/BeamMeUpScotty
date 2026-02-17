using System.Diagnostics;
using System.Text.Json;
using BeamMeUpScotty.Models;

namespace BeamMeUpScotty.Services;

public sealed class HardwareHashException : Exception
{
    public HardwareHashException(string message) : base(message) { }
}

public sealed class HardwareHashService : IHardwareHashService
{
    public async Task<DeviceInfo> GetHardwareHashAsync(CancellationToken ct = default)
    {
        var scriptContent = @"
$serial = (Get-CimInstance -Class Win32_BIOS).SerialNumber
$cs = Get-CimInstance -Class Win32_ComputerSystem
$hash = $null
$pkid = $null
try {
    $session = New-CimSession
    $devDetail = Get-CimInstance -CimSession $session -Namespace root/cimv2/mdm/dmmap -Class MDM_DevDetail_Ext01 -Filter ""InstanceID='Ext' AND ParentID='./DevDetail'"" -ErrorAction Stop
    $hash = $devDetail.DeviceHardwareData
} catch { }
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
} | ConvertTo-Json
";

        var tempScript = Path.Combine(Path.GetTempPath(), $"bmups_{Guid.NewGuid():N}.ps1");
        try
        {
            await File.WriteAllTextAsync(tempScript, scriptContent, ct);

            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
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
                throw new HardwareHashException(string.IsNullOrWhiteSpace(error) ? "PowerShell exited with an error" : error.Trim());

            if (string.IsNullOrWhiteSpace(output))
                throw new HardwareHashException("No output from hardware info query");

            return JsonSerializer.Deserialize<DeviceInfo>(output, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new HardwareHashException("Failed to parse hardware info response");
        }
        finally
        {
            try { File.Delete(tempScript); } catch { }
        }
    }
}
