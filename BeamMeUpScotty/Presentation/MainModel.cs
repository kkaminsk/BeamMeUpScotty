using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;

namespace BeamMeUpScotty.Presentation;

#pragma warning disable MVVMTK0045

public partial class MainModel : ObservableObject
{
    private readonly IHardwareHashService _hashService;
    private readonly IAudioService _audioService;
    private readonly IGraphService _graphService;
    private readonly ICredentialStore _credentialStore;
    private readonly INavigationService _navigationService;
    private readonly ILogger<MainModel> _logger;

    public MainModel(
        IHardwareHashService hashService,
        IAudioService audioService,
        IGraphService graphService,
        ICredentialStore credentialStore,
        INavigationService navigationService,
        ILogger<MainModel> logger)
    {
        _hashService = hashService;
        _audioService = audioService;
        _graphService = graphService;
        _credentialStore = credentialStore;
        _navigationService = navigationService;
        _logger = logger;
    }

    [ObservableProperty] private DeviceInfo? _deviceInfo;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private string _tenantName = string.Empty;
    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private bool _isWorking;
    [ObservableProperty] private string _groupTag = string.Empty;
    [ObservableProperty] private string _expiryWarning = string.Empty;

    [RelayCommand]
    private async Task GetHardwareInfoAsync()
    {
        IsWorking = true;
        StatusMessage = "Retrieving hardware info...";
        _audioService.Play("retrieve");
        _logger.LogInformation("Retrieving hardware info");

        try
        {
            var info = await _hashService.GetHardwareHashAsync();
            DeviceInfo = info;

            if (string.IsNullOrWhiteSpace(info.HardwareHash))
            {
                StatusMessage = "⚠️ Hardware hash unavailable — this device may not support Autopilot " +
                    "(Cloud PC, VM, or not running as admin). Device info shown for reference only.";
                _logger.LogWarning("Hardware hash unavailable");
            }
            else
            {
                StatusMessage = "Hardware info retrieved successfully.";
                _logger.LogInformation("Hardware info retrieved: {Serial}", info.SerialNumber);
            }
        }
        catch (HardwareHashException ex)
        {
            StatusMessage = $"Error: {ex.Message}";
            TenantName = string.Empty;
            _logger.LogError(ex, "Hardware hash error");
        }
        catch (Exception ex)
        {
            StatusMessage = $"Unable to retrieve hardware info: {ex.Message}";
            TenantName = string.Empty;
            _logger.LogError(ex, "Unexpected error retrieving hardware info");
        }
        finally
        {
            IsWorking = false;
        }
    }

    [RelayCommand]
    private async Task UploadToIntuneAsync()
    {
        try
        {
            if (DeviceInfo is null) return;

            if (string.IsNullOrWhiteSpace(DeviceInfo.HardwareHash))
            {
                StatusMessage = "❌ Cannot upload — no hardware hash available on this device.";
                return;
            }

            TenantName = "Connecting...";
            StatusMessage = "Connecting to Microsoft Graph...";
            _logger.LogInformation("Connecting to Microsoft Graph");

            var creds = _credentialStore.Load();
            if (creds is null)
            {
                StatusMessage = "❌ No credentials configured. Please run setup first.";
                TenantName = string.Empty;
                return;
            }

            if (_credentialStore.IsExpiringSoon())
            {
                var days = (creds.CertificateExpiry - DateTimeOffset.UtcNow).Days;
                ExpiryWarning = days <= 0
                    ? "Your app credentials have expired. Please re-run setup."
                    : $"Your app credentials expire in {days} days. Please re-run setup to renew.";
            }

            await _graphService.InitializeAsync(creds);
            var valid = await _graphService.ValidateConnectionAsync();
            IsConnected = valid;

            if (valid)
            {
                var name = await _graphService.GetTenantDisplayNameAsync();
                TenantName = name ?? "Connected";
            }
            else
            {
                TenantName = "Connection failed";
                StatusMessage = "❌ Cannot upload — failed to connect to Microsoft Graph.";
                return;
            }

            _audioService.Play("upload");

            _navigationService.NavigateTo<UploadProgressModel>(
                new UploadRequest(DeviceInfo, GroupTag));
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ Upload error: {ex.Message}";
            _logger.LogError(ex, "Upload error");
        }
    }

    [RelayCommand]
    private async Task ExportJsonAsync()
    {
        if (DeviceInfo is null) return;

        try
        {
            var picker = new FileSavePicker();
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(
                ((App)Application.Current).GetMainWindow());
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            picker.SuggestedFileName = $"AutopilotHash_{DeviceInfo.SerialNumber}";
            picker.FileTypeChoices.Add("JSON", new List<string> { ".json" });

            var file = await picker.PickSaveFileAsync();
            if (file is null) return;

            var export = new
            {
                DeviceInfo,
                GroupTag,
                ExportedAt = DateTimeOffset.UtcNow
            };
            var json = JsonSerializer.Serialize(export, new JsonSerializerOptions { WriteIndented = true });
            await Windows.Storage.FileIO.WriteTextAsync(file, json);
            StatusMessage = $"Exported to {file.Path}";
            _logger.LogInformation("Exported device info to {Path}", file.Path);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Export failed: {ex.Message}";
            _logger.LogError(ex, "JSON export failed");
        }
    }

    public static void CopyToClipboard(string value)
    {
        var dp = new DataPackage();
        dp.SetText(value);
        Clipboard.SetContent(dp);
    }
}

public sealed record UploadRequest(DeviceInfo Device, string? GroupTag);
