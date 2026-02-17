using BeamMeUpScotty.Models;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Identity.Client;
using Microsoft.Kiota.Abstractions.Authentication;

namespace BeamMeUpScotty.Services;

public sealed class GraphService : IGraphService
{
    private GraphServiceClient? _client;

    public Task InitializeAsync(StoredCredentials credentials)
    {
        var confidentialClient = ConfidentialClientApplicationBuilder
            .Create(credentials.ClientId)
            .WithAuthority($"https://login.microsoftonline.com/{credentials.TenantId}")
            .WithClientSecret(credentials.ClientSecret)
            .Build();

        var authProvider = new BaseBearerTokenAuthenticationProvider(
            new TokenProvider(confidentialClient));

        _client = new GraphServiceClient(authProvider);
        return Task.CompletedTask;
    }

    public async Task<bool> ValidateConnectionAsync(CancellationToken ct = default)
    {
        if (_client is null) return false;
        try
        {
            await _client.Organization.GetAsync(cancellationToken: ct);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<string> UploadDeviceIdentityAsync(DeviceInfo device, string? groupTag = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(_client);

        if (string.IsNullOrWhiteSpace(device.HardwareHash))
            throw new InvalidOperationException(
                "No hardware hash available. This device may not support Autopilot registration " +
                "(e.g., Cloud PCs, VMs, or devices without MDM enrollment).");

        var identity = new ImportedWindowsAutopilotDeviceIdentity
        {
            SerialNumber = device.SerialNumber,
            HardwareIdentifier = Convert.FromBase64String(device.HardwareHash),
            ProductKey = device.ProductKeyID,
            GroupTag = groupTag ?? string.Empty,
        };

        var result = await _client.DeviceManagement
            .ImportedWindowsAutopilotDeviceIdentities
            .PostAsync(identity, cancellationToken: ct);

        return result?.Id ?? throw new InvalidOperationException("Upload returned no ID");
    }

    public async Task<Models.UploadStatus> CheckImportStatusAsync(string importId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(_client);

        var result = await _client.DeviceManagement
            .ImportedWindowsAutopilotDeviceIdentities[importId]
            .GetAsync(cancellationToken: ct);

        var state = result?.State?.DeviceImportStatus;

        return state switch
        {
            ImportedWindowsAutopilotDeviceIdentityImportStatus.Complete => new Models.UploadStatus
            {
                CurrentStep = UploadStep.Verified,
                StatusMessage = "Device successfully registered!"
            },
            ImportedWindowsAutopilotDeviceIdentityImportStatus.Error => new Models.UploadStatus
            {
                CurrentStep = UploadStep.Error,
                StatusMessage = "Import failed",
                ErrorDetail = result?.State?.DeviceErrorCode?.ToString() ?? "Unknown error"
            },
            ImportedWindowsAutopilotDeviceIdentityImportStatus.Pending => new Models.UploadStatus
            {
                CurrentStep = UploadStep.Processing,
                StatusMessage = "Processing import..."
            },
            _ => new Models.UploadStatus
            {
                CurrentStep = UploadStep.Submitting,
                StatusMessage = "Submitting device identity..."
            }
        };
    }

    public async Task<string?> GetTenantDisplayNameAsync(CancellationToken ct = default)
    {
        if (_client is null) return null;
        try
        {
            var org = await _client.Organization.GetAsync(cancellationToken: ct);
            return org?.Value?.FirstOrDefault()?.DisplayName;
        }
        catch
        {
            return null;
        }
    }

    private sealed class TokenProvider : IAccessTokenProvider
    {
        private readonly IConfidentialClientApplication _app;

        public TokenProvider(IConfidentialClientApplication app) => _app = app;

        public AllowedHostsValidator AllowedHostsValidator { get; } = new();

        public async Task<string> GetAuthorizationTokenAsync(
            Uri uri,
            Dictionary<string, object>? additionalAuthenticationContext = null,
            CancellationToken cancellationToken = default)
        {
            var result = await _app.AcquireTokenForClient(new[] { "https://graph.microsoft.com/.default" })
                .ExecuteAsync(cancellationToken);
            return result.AccessToken;
        }
    }
}
