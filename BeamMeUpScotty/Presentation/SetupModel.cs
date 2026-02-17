using BeamMeUpScotty.Services;
using Microsoft.Identity.Client;

namespace BeamMeUpScotty.Presentation;

public partial record SetupModel
{
    private readonly IAppRegistrationService _appRegService;
    private readonly ICredentialStore _credentialStore;
    private readonly INavigator _navigator;
    private readonly IOptions<AppConfig> _config;

    public SetupModel(
        IAppRegistrationService appRegService,
        ICredentialStore credentialStore,
        INavigator navigator,
        IOptions<AppConfig> config)
    {
        _appRegService = appRegService;
        _credentialStore = credentialStore;
        _navigator = navigator;
        _config = config;
    }

    public IState<string> TenantId => State<string>.Value(this, () => string.Empty);
    public IState<string> StatusMessage => State<string>.Value(this, () => "Ready");
    public IState<bool> IsWorking => State<bool>.Value(this, () => false);

    public async ValueTask SignInAndConfigure(CancellationToken ct)
    {
        await IsWorking.UpdateAsync(_ => true, ct);
        await StatusMessage.UpdateAsync(_ => "Signing in...", ct);

        try
        {
            var bootstrapClientId = _config.Value?.BootstrapClientId ?? "YOUR-BOOTSTRAP-CLIENT-ID";
            var tenantId = await TenantId;
            var authority = string.IsNullOrWhiteSpace(tenantId)
                ? "https://login.microsoftonline.com/common"
                : $"https://login.microsoftonline.com/{tenantId}";

            var pca = PublicClientApplicationBuilder
                .Create(bootstrapClientId)
                .WithAuthority(authority)
                .WithRedirectUri("http://localhost")
                .Build();

            var authResult = await pca
                .AcquireTokenInteractive(new[] { "https://graph.microsoft.com/Application.ReadWrite.All", "https://graph.microsoft.com/AppRoleAssignment.ReadWrite.All" })
                .WithPrompt(Prompt.SelectAccount)
                .ExecuteAsync(ct);

            await StatusMessage.UpdateAsync(_ => "Creating app registration...", ct);

            var result = await _appRegService.CreateAppRegistrationAsync(
                authResult.AccessToken, tenantId, ct);

            var credentials = new Models.StoredCredentials(
                TenantId: result.TenantId,
                ClientId: result.ClientId,
                ClientSecret: result.ClientSecret,
                AppObjectId: result.AppObjectId,
                ConfiguredBy: authResult.Account?.Username ?? "unknown",
                ConfiguredAt: DateTimeOffset.UtcNow,
                SecretExpiry: result.SecretExpiry);

            _credentialStore.Save(credentials);

            await StatusMessage.UpdateAsync(_ => "Setup complete!", ct);
            await _navigator.NavigateViewModelAsync<MainModel>(this, qualifier: Qualifiers.ClearBackStack, cancellation: ct);
        }
        catch (MsalClientException ex) when (ex.ErrorCode == "authentication_canceled")
        {
            await StatusMessage.UpdateAsync(_ => "Sign-in was cancelled. Click Sign In to try again.", ct);
        }
        catch (Exception ex)
        {
            await StatusMessage.UpdateAsync(_ => $"Error: {ex.Message}", ct);
        }
        finally
        {
            await IsWorking.UpdateAsync(_ => false, ct);
        }
    }
}
