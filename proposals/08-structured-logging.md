# Proposal 08: Add Structured Logging

## Summary

Add structured logging to `%LOCALAPPDATA%\BeamMeUpScotty\logs\` using `Serilog` with a rolling file sink. Phase 1 is strictly offline logging — no Application Insights or cloud telemetry.

## Current State

The app has no logging infrastructure. Errors are shown in the UI but not persisted. The Uno hosting configuration has a logging section, but it only configures Uno's internal logging:

```csharp
.UseLogging(configure: (context, logBuilder) =>
{
    logBuilder.SetMinimumLevel(
        context.HostingEnvironment.IsDevelopment() ? LogLevel.Information : LogLevel.Warning)
        .CoreLogLevel(LogLevel.Warning);
}, enableUnoLogging: true)
```

There are no `ILogger<T>` injections in any service class.

## Proposed Change

### 1. Add NuGet Packages

```xml
<PackageReference Include="Serilog" Version="4.*" />
<PackageReference Include="Serilog.Extensions.Hosting" Version="8.*" />
<PackageReference Include="Serilog.Sinks.File" Version="6.*" />
```

### 2. Configure Serilog in App Startup

```csharp
using Serilog;

// In App startup (App.xaml.cs)
var logPath = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "BeamMeUpScotty", "logs", "beammeupscotty-.log");

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.File(logPath,
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

// If using Microsoft.Extensions.Hosting:
builder.Services.AddSerilog();
// Or if manual DI:
builder.Services.AddLogging(lb => lb.AddSerilog());
```

### 3. Add ILogger to All Services

#### HardwareHashService
```csharp
public sealed class HardwareHashService : IHardwareHashService
{
    private readonly ILogger<HardwareHashService> _logger;

    public HardwareHashService(ILogger<HardwareHashService> logger)
    {
        _logger = logger;
    }

    public async Task<DeviceInfo> GetHardwareHashAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Starting hardware hash retrieval using {PowerShell}", PowerShellPath.Value);
        // ...
        if (process.ExitCode != 0)
        {
            _logger.LogError("PowerShell exited with code {ExitCode}: {Error}", process.ExitCode, error);
            throw new HardwareHashException(...);
        }

        _logger.LogInformation("Hardware hash retrieved for {SerialNumber}, hash present: {HasHash}",
            result.SerialNumber, !string.IsNullOrEmpty(result.HardwareHash));
        return result;
    }
}
```

#### GraphService
```csharp
public sealed class GraphService : IGraphService
{
    private readonly ILogger<GraphService> _logger;

    public GraphService(ILogger<GraphService> logger) => _logger = logger;

    public async Task<string> UploadDeviceIdentityAsync(DeviceInfo device, string? groupTag, CancellationToken ct)
    {
        _logger.LogInformation("Uploading device {SerialNumber} with group tag '{GroupTag}'",
            device.SerialNumber, groupTag);
        // ...
        _logger.LogInformation("Upload submitted, import ID: {ImportId}", result.Id);
        return result.Id;
    }

    public async Task<UploadStatus> CheckImportStatusAsync(string importId, CancellationToken ct)
    {
        _logger.LogDebug("Checking import status for {ImportId}", importId);
        // ...
        _logger.LogInformation("Import {ImportId} status: {Status}", importId, state);
        return status;
    }
}
```

#### CredentialStore
```csharp
public sealed class CredentialStore : ICredentialStore
{
    private readonly ILogger<CredentialStore> _logger;

    public CredentialStore(ILogger<CredentialStore> logger) => _logger = logger;

    public StoredCredentials? Load()
    {
        _logger.LogDebug("Loading credentials from {Path}", StorePath);
        if (!File.Exists(StorePath))
        {
            _logger.LogInformation("No credentials file found");
            return null;
        }
        // ...
    }
}
```

#### AppRegistrationService
```csharp
public sealed class AppRegistrationService : IAppRegistrationService
{
    private readonly ILogger<AppRegistrationService> _logger;

    public async Task<AppRegistrationResult> CreateAppRegistrationAsync(...)
    {
        _logger.LogInformation("Creating app registration for {MachineName}", Environment.MachineName);
        // ... each step logged
        _logger.LogInformation("App registration created: {ClientId} in tenant {TenantId}",
            app.AppId, resolvedTenantId);
    }
}
```

### 4. Log Application Lifecycle

```csharp
// In App.OnLaunched:
Log.Information("BeamMeUpScotty starting, version {Version}, admin: {IsAdmin}",
    typeof(App).Assembly.GetName().Version,
    ElevationHelper.IsRunningAsAdmin());

// On exit:
Log.CloseAndFlush();
```

### Log Output Location

```
%LOCALAPPDATA%\BeamMeUpScotty\logs\
├── beammeupscotty-20260218.log
├── beammeupscotty-20260217.log
└── ...  (retained 14 days)
```

### Example Log Output

```
2026-02-18 08:30:00.123 -07:00 [INF] BeamMeUpScotty starting, version 1.0.0.0, admin: True
2026-02-18 08:30:05.456 -07:00 [INF] HardwareHashService Starting hardware hash retrieval using pwsh.exe
2026-02-18 08:30:07.789 -07:00 [INF] HardwareHashService Hardware hash retrieved for ABC123, hash present: True
2026-02-18 08:30:15.012 -07:00 [INF] CredentialStore Loading credentials from C:\Users\...\credentials.enc
2026-02-18 08:30:15.234 -07:00 [INF] GraphService Uploading device ABC123 with group tag 'IT-Dept'
2026-02-18 08:30:16.567 -07:00 [INF] GraphService Upload submitted, import ID: 12345-abcde
2026-02-18 08:30:31.890 -07:00 [DBG] GraphService Checking import status for 12345-abcde
2026-02-18 08:30:32.123 -07:00 [INF] GraphService Import 12345-abcde status: Complete
```

## Files to Modify

| File | Change |
|---|---|
| `BeamMeUpScotty.csproj` | Add Serilog packages |
| `App.xaml.cs` | Configure Serilog, log app lifecycle |
| `Services/HardwareHashService.cs` | Add `ILogger<T>`, log operations |
| `Services/GraphService.cs` | Add `ILogger<T>`, log operations |
| `Services/CredentialStore.cs` | Add `ILogger<T>`, log operations |
| `Services/AppRegistrationService.cs` | Add `ILogger<T>`, log operations |
| `Services/IHardwareHashService.cs` | No change (DI resolves logger) |
| `Services/IGraphService.cs` | No change |
| `Services/ICredentialStore.cs` | No change |
| `Services/IAppRegistrationService.cs` | No change |

## Acceptance Criteria

- [ ] Serilog configured with rolling daily log files
- [ ] Logs written to `%LOCALAPPDATA%\BeamMeUpScotty\logs\`
- [ ] Log files retained for 14 days
- [ ] All four services have `ILogger<T>` injected and used
- [ ] Application start/stop logged with version and admin status
- [ ] Hardware hash retrieval logged (serial number, success/failure)
- [ ] Graph API operations logged (upload, status checks)
- [ ] Credential operations logged (load, save — NOT credential values)
- [ ] Errors logged with full exception details
- [ ] No sensitive data (secrets, hashes, tokens) in log output
- [ ] No cloud/remote logging — strictly local files

## Estimated Effort

**Medium — 1-2 days**

Adding Serilog is straightforward. The bulk of the work is adding meaningful log statements to each service.

## Dependencies

- Easier after proposal 01 (WinUI 3), but can be done with Uno project too
- Serilog integrates with `Microsoft.Extensions.Logging` either way
