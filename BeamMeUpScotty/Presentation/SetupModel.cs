using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Identity.Client;

namespace BeamMeUpScotty.Presentation;

#pragma warning disable MVVMTK0045

public partial class SetupModel : ObservableObject
{
    private readonly IAppRegistrationService _appRegService;
    private readonly ICredentialStore _credentialStore;
    private readonly INavigationService _navigationService;
    private readonly IOptions<AppConfig> _config;
    private readonly ILogger<SetupModel> _logger;

    public SetupModel(
        IAppRegistrationService appRegService,
        ICredentialStore credentialStore,
        INavigationService navigationService,
        IOptions<AppConfig> config,
        ILogger<SetupModel> logger)
    {
        _appRegService = appRegService;
        _credentialStore = credentialStore;
        _navigationService = navigationService;
        _config = config;
        _logger = logger;
    }

    [ObservableProperty] private string _tenantId = string.Empty;
    [ObservableProperty] private string _statusMessage = "Ready";
    [ObservableProperty] private bool _isWorking;

    [RelayCommand]
    private async Task SignInAndConfigureAsync()
    {
        IsWorking = true;
        StatusMessage = "Signing in...";
        _logger.LogInformation("Starting sign-in and configuration");

        try
        {
            var bootstrapClientId = _config.Value?.BootstrapClientId ?? "YOUR-BOOTSTRAP-CLIENT-ID";
            var authority = string.IsNullOrWhiteSpace(TenantId)
                ? "https://login.microsoftonline.com/common"
                : $"https://login.microsoftonline.com/{TenantId}";

            var pca = PublicClientApplicationBuilder
                .Create(bootstrapClientId)
                .WithAuthority(authority)
                .WithRedirectUri("http://localhost")
                .Build();

            var authResult = await pca
                .AcquireTokenInteractive(new[] {
                    "https://graph.microsoft.com/Application.ReadWrite.All",
                    "https://graph.microsoft.com/AppRoleAssignment.ReadWrite.All"
                })
                .WithPrompt(Prompt.SelectAccount)
                .ExecuteAsync();

            StatusMessage = "Creating app registration with certificate...";
            _logger.LogInformation("Creating app registration");

            var result = await _appRegService.CreateAppRegistrationAsync(
                authResult.AccessToken, TenantId);

            var credentials = new StoredCredentials(
                TenantId: result.TenantId,
                ClientId: result.ClientId,
                CertificateThumbprint: result.CertificateThumbprint,
                AppObjectId: result.AppObjectId,
                ConfiguredBy: authResult.Account?.Username ?? "unknown",
                ConfiguredAt: DateTimeOffset.UtcNow,
                CertificateExpiry: result.CertificateExpiry);

            _credentialStore.Save(credentials);

            StatusMessage = "Setup complete!";
            _logger.LogInformation("Setup complete for tenant {TenantId}", result.TenantId);

            _navigationService.NavigateTo<MainModel>();
            _navigationService.ClearBackStack();
        }
        catch (MsalClientException ex) when (ex.ErrorCode == "authentication_canceled")
        {
            StatusMessage = "Sign-in was cancelled. Click Sign In to try again.";
            _logger.LogWarning("Sign-in cancelled");
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
            _logger.LogError(ex, "Setup error");
        }
        finally
        {
            IsWorking = false;
        }
    }
}
