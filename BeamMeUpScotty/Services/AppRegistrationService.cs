using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using BeamMeUpScotty.Models;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Kiota.Abstractions.Authentication;

namespace BeamMeUpScotty.Services;

public sealed class AppRegistrationService : IAppRegistrationService
{
    private const string GraphResourceAppId = "00000003-0000-0000-c000-000000000000";
    private const string DeviceMgmtRoleId = "78145de6-330d-4a04-be18-7f2b0a4e3362";

    private readonly ILogger<AppRegistrationService> _logger;

    public AppRegistrationService(ILogger<AppRegistrationService> logger)
    {
        _logger = logger;
    }

    public async Task<AppRegistrationResult> CreateAppRegistrationAsync(
        string accessToken, string? tenantId = null, CancellationToken ct = default)
    {
        var authProvider = new BaseBearerTokenAuthenticationProvider(
            new StaticTokenProvider(accessToken));
        var client = new GraphServiceClient(authProvider);

        _logger.LogInformation("Creating app registration");

        // Generate self-signed certificate
        var certExpiry = DateTimeOffset.UtcNow.AddYears(2);
        using var rsa = RSA.Create(2048);
        var certRequest = new CertificateRequest(
            $"CN=BeamMeUpScotty-{Environment.MachineName}",
            rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var cert = certRequest.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddMinutes(-5), certExpiry);

        // Store certificate in CurrentUser store
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadWrite);
        store.Add(cert);
        store.Close();

        var thumbprint = cert.Thumbprint;
        _logger.LogInformation("Self-signed certificate created with thumbprint {Thumbprint}", thumbprint);

        // Create application
        var app = await client.Applications.PostAsync(new Microsoft.Graph.Models.Application
        {
            DisplayName = $"Autopilot Hash Uploader - {Environment.MachineName}",
            SignInAudience = "AzureADMyOrg",
            RequiredResourceAccess = new List<RequiredResourceAccess>
            {
                new()
                {
                    ResourceAppId = GraphResourceAppId,
                    ResourceAccess = new List<ResourceAccess>
                    {
                        new()
                        {
                            Id = Guid.Parse(DeviceMgmtRoleId),
                            Type = "Role"
                        }
                    }
                }
            },
            KeyCredentials = new List<KeyCredential>
            {
                new()
                {
                    DisplayName = "BeamMeUpScotty Certificate",
                    Type = "AsymmetricX509Cert",
                    Usage = "Verify",
                    Key = cert.GetRawCertData(),
                    StartDateTime = cert.NotBefore,
                    EndDateTime = cert.NotAfter
                }
            }
        }, cancellationToken: ct) ?? throw new InvalidOperationException("Failed to create app registration");

        _logger.LogInformation("App registration created: {AppId}", app.AppId);

        // Create service principal
        var sp = await client.ServicePrincipals.PostAsync(new ServicePrincipal
        {
            AppId = app.AppId
        }, cancellationToken: ct) ?? throw new InvalidOperationException("Failed to create service principal");

        // Find Graph service principal for admin consent
        var graphSps = await client.ServicePrincipals.GetAsync(config =>
        {
            config.QueryParameters.Filter = $"appId eq '{GraphResourceAppId}'";
        }, cancellationToken: ct);

        var graphSpId = graphSps?.Value?.FirstOrDefault()?.Id
            ?? throw new InvalidOperationException("Could not find Microsoft Graph service principal");

        // Grant admin consent
        await client.ServicePrincipals[sp.Id].AppRoleAssignments.PostAsync(
            new AppRoleAssignment
            {
                PrincipalId = Guid.Parse(sp.Id!),
                ResourceId = Guid.Parse(graphSpId),
                AppRoleId = Guid.Parse(DeviceMgmtRoleId)
            }, cancellationToken: ct);

        _logger.LogInformation("Admin consent granted");

        // Resolve tenant ID
        var resolvedTenantId = tenantId;
        if (string.IsNullOrEmpty(resolvedTenantId))
        {
            var org = await client.Organization.GetAsync(cancellationToken: ct);
            resolvedTenantId = org?.Value?.FirstOrDefault()?.Id
                ?? throw new InvalidOperationException("Could not determine tenant ID");
        }

        return new AppRegistrationResult
        {
            ClientId = app.AppId!,
            CertificateThumbprint = thumbprint,
            AppObjectId = app.Id!,
            TenantId = resolvedTenantId,
            CertificateExpiry = certExpiry
        };
    }

    private sealed class StaticTokenProvider : IAccessTokenProvider
    {
        private readonly string _token;
        public StaticTokenProvider(string token) => _token = token;
        public AllowedHostsValidator AllowedHostsValidator { get; } = new();
        public Task<string> GetAuthorizationTokenAsync(
            Uri uri,
            Dictionary<string, object>? additionalAuthenticationContext = null,
            CancellationToken cancellationToken = default) => Task.FromResult(_token);
    }
}
