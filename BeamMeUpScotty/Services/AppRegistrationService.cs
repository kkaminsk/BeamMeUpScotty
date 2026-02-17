using System.Text.Json;
using BeamMeUpScotty.Models;
using Microsoft.Graph;
using Microsoft.Graph.Applications.Item.AddPassword;
using Microsoft.Graph.Models;
using Microsoft.Kiota.Abstractions.Authentication;

namespace BeamMeUpScotty.Services;

public sealed class AppRegistrationService : IAppRegistrationService
{
    private const string GraphResourceAppId = "00000003-0000-0000-c000-000000000000";
    private const string DeviceMgmtRoleId = "78145de6-330d-4a04-be18-7f2b0a4e3362";

    public async Task<AppRegistrationResult> CreateAppRegistrationAsync(
        string accessToken, string? tenantId = null, CancellationToken ct = default)
    {
        var authProvider = new BaseBearerTokenAuthenticationProvider(
            new StaticTokenProvider(accessToken));
        var client = new GraphServiceClient(authProvider);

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
            }
        }, cancellationToken: ct) ?? throw new InvalidOperationException("Failed to create app registration");

        // Add client secret
        var secret = await client.Applications[app.Id].AddPassword.PostAsync(
            new AddPasswordPostRequestBody
            {
                PasswordCredential = new PasswordCredential
                {
                    DisplayName = "AutopilotUploader",
                    EndDateTime = DateTimeOffset.UtcNow.AddYears(2)
                }
            }, cancellationToken: ct) ?? throw new InvalidOperationException("Failed to create client secret");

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
            ClientSecret = secret.SecretText!,
            AppObjectId = app.Id!,
            TenantId = resolvedTenantId,
            SecretExpiry = secret.EndDateTime ?? DateTimeOffset.UtcNow.AddYears(2)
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
