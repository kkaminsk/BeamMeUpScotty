# Proposal: Structured Logging

## Summary

Add structured logging to `%LOCALAPPDATA%\BeamMeUpScotty\logs\` using Serilog with a rolling file sink. Phase 1 is strictly offline — no Application Insights or cloud telemetry.

## Current State

No file logging. The app uses Uno's built-in `ILogger` configured in `App.xaml.cs` for debug console output only:
```csharp
.UseLogging(configure: (context, logBuilder) =>
{
    logBuilder.SetMinimumLevel(
        context.HostingEnvironment.IsDevelopment()
            ? LogLevel.Information
            : LogLevel.Warning);
}, enableUnoLogging: true)
```

No log files are written. When issues occur in production, there's no diagnostic trail.

## Proposed Change

Add Serilog with rolling file logging to all services.

## Implementation Details

### Package: Add to .csproj

```xml
<PackageReference Include="Serilog" Version="4.*" />
<PackageReference Include="Serilog.Extensions.Logging" Version="8.*" />
<PackageReference Include="Serilog.Sinks.File" Version="6.*" />
```

### Configure in App.xaml.cs (post-migration)

```csharp
using Serilog;

var logPath = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "BeamMeUpScotty", "logs", "app-.log");

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.File(logPath,
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

services.AddLogging(builder => builder.AddSerilog(dispose: true));
```

### Add ILogger to All Services

Each service receives `ILogger<T>` via DI:

**GraphService.cs:**
```csharp
private readonly ILogger<GraphService> _logger;

public GraphService(ILogger<GraphService> logger) => _logger = logger;

public async Task InitializeAsync(StoredCredentials credentials)
{
    _logger.LogInformation("Initializing Graph client for tenant {TenantId}", credentials.TenantId);
    // ...
}

public async Task<string> UploadDeviceIdentityAsync(DeviceInfo device, string? groupTag, CancellationToken ct)
{
    _logger.LogInformation("Uploading device {SerialNumber} with group tag '{GroupTag}'",
        device.SerialNumber, groupTag);
    // ...
    _logger.LogInformation("Upload submitted, import ID: {ImportId}", result.Id);
}
```

**HardwareHashService.cs:**
```csharp
_logger.LogInformation("Using PowerShell: {PowerShellPath}", psPath);
_logger.LogInformation("Hardware hash retrieved for {SerialNumber}", info.SerialNumber);
_logger.LogWarning("Hardware hash is empty for device {SerialNumber}", info.SerialNumber);
_logger.LogError("PowerShell error: {Error}", error);
```

**CredentialStore.cs:**
```csharp
_logger.LogInformation("Credentials loaded, expires {Expiry}", creds.SecretExpiry);
_logger.LogWarning("Credentials expiring in {Days} days", days);
```

**AppRegistrationService.cs:**
```csharp
_logger.LogInformation("Creating app registration for {MachineName}", Environment.MachineName);
_logger.LogInformation("App registration created: {ClientId}", app.AppId);
```

### Log Location

```
%LOCALAPPDATA%\BeamMeUpScotty\logs\
├── app-20260218.log
├── app-20260217.log
└── ...  (rolling, 14 days retained)
```

### What to Log (Guidelines)

| Level | What |
|-------|------|
| Information | App startup, PS version used, upload start/complete, setup complete |
| Warning | Empty hardware hash, expiring credentials, retry scenarios |
| Error | PowerShell failures, Graph API errors, certificate not found |
| Debug | Raw API responses (dev builds only) |

### What NOT to Log

- Full hardware hashes (truncate to first 20 chars)
- Client secrets or certificate private keys
- Full access tokens

## Acceptance Criteria

- [ ] Serilog configured with rolling daily file sink
- [ ] Logs written to `%LOCALAPPDATA%\BeamMeUpScotty\logs\`
- [ ] 14-day retention with automatic cleanup
- [ ] All services inject and use `ILogger<T>`
- [ ] Structured properties used (not string concatenation)
- [ ] Sensitive data not logged (secrets, full hashes)
- [ ] No cloud/remote telemetry in Phase 1
- [ ] Log files are readable text with timestamps

## Estimated Effort

**Medium — 1-2 days**

Setup is quick; the work is adding meaningful log statements throughout all services.

## Dependencies

- None (can be done before or after WinUI 3 migration)
