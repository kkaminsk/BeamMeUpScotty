using BeamMeUpScotty.Models;
using BeamMeUpScotty.Services;
using Windows.ApplicationModel.DataTransfer;

namespace BeamMeUpScotty.Presentation;

public partial record MainModel
{
    private readonly IHardwareHashService _hashService;
    private readonly IAudioService _audioService;
    private readonly IGraphService _graphService;
    private readonly ICredentialStore _credentialStore;
    private readonly INavigator _navigator;

    public MainModel(
        IHardwareHashService hashService,
        IAudioService audioService,
        IGraphService graphService,
        ICredentialStore credentialStore,
        INavigator navigator)
    {
        _hashService = hashService;
        _audioService = audioService;
        _graphService = graphService;
        _credentialStore = credentialStore;
        _navigator = navigator;
    }

    public IState<DeviceInfo> DeviceInfo => State<DeviceInfo>.Empty(this);
    public IState<string> StatusMessage => State<string>.Value(this, () => string.Empty);
    public IState<string> TenantName => State<string>.Value(this, () => string.Empty);
    public IState<bool> IsConnected => State<bool>.Value(this, () => false);
    public IState<bool> IsWorking => State<bool>.Value(this, () => false);
    public IState<string> GroupTag => State<string>.Value(this, () => string.Empty);
    public IState<string> ExpiryWarning => State<string>.Value(this, () => string.Empty);

    public async ValueTask GetHardwareInfo(CancellationToken ct)
    {
        await IsWorking.UpdateAsync(_ => true, ct);
        await StatusMessage.UpdateAsync(_ => "Retrieving hardware info...", ct);
        _audioService.Play("retrieve");

        try
        {
            var info = await _hashService.GetHardwareHashAsync(ct);
            await DeviceInfo.UpdateAsync(_ => info, ct);

            if (string.IsNullOrWhiteSpace(info.HardwareHash))
            {
                await StatusMessage.UpdateAsync(_ =>
                    "⚠️ Hardware hash unavailable — this device may not support Autopilot " +
                    "(Cloud PC, VM, or not running as admin). Device info shown for reference only.", ct);
            }
            else
            {
                await StatusMessage.UpdateAsync(_ => "Hardware info retrieved successfully.", ct);
            }
        }
        catch (HardwareHashException ex)
        {
            await StatusMessage.UpdateAsync(_ => $"Error: {ex.Message}", ct);
            await TenantName.UpdateAsync(_ => string.Empty, ct);
        }
        catch (Exception ex)
        {
            await StatusMessage.UpdateAsync(_ => $"Unable to retrieve hardware info: {ex.Message}", ct);
            await TenantName.UpdateAsync(_ => string.Empty, ct);
        }
        finally
        {
            await IsWorking.UpdateAsync(_ => false, ct);
        }
    }

    public async ValueTask UploadToIntune(CancellationToken ct)
    {
        try
        {
            var device = await DeviceInfo;
            if (device is null) return;

            if (string.IsNullOrWhiteSpace(device.HardwareHash))
            {
                await StatusMessage.UpdateAsync(_ =>
                    "❌ Cannot upload — no hardware hash available on this device.", ct);
                return;
            }

            // Connect to Graph
            await TenantName.UpdateAsync(_ => "Connecting...", ct);
            await StatusMessage.UpdateAsync(_ => "Connecting to Microsoft Graph...", ct);

            var creds = _credentialStore.Load();
            if (creds is null)
            {
                await StatusMessage.UpdateAsync(_ =>
                    "❌ No credentials configured. Please run setup first.", ct);
                await TenantName.UpdateAsync(_ => string.Empty, ct);
                return;
            }

            if (_credentialStore.IsExpiringSoon())
            {
                var days = (creds.SecretExpiry - DateTimeOffset.UtcNow).Days;
                await ExpiryWarning.UpdateAsync(_ => days <= 0
                    ? "Your app credentials have expired. Please re-run setup."
                    : $"Your app credentials expire in {days} days. Please re-run setup to renew.",
                    ct);
            }

            await _graphService.InitializeAsync(creds);
            var valid = await _graphService.ValidateConnectionAsync(ct);
            await IsConnected.UpdateAsync(_ => valid, ct);

            if (valid)
            {
                var name = await _graphService.GetTenantDisplayNameAsync(ct);
                await TenantName.UpdateAsync(_ => name ?? "Connected", ct);
            }
            else
            {
                await TenantName.UpdateAsync(_ => "Connection failed", ct);
                await StatusMessage.UpdateAsync(_ =>
                    "❌ Cannot upload — failed to connect to Microsoft Graph.", ct);
                return;
            }

            _audioService.Play("upload");
            var groupTag = await GroupTag;

            await _navigator.NavigateViewModelAsync<UploadProgressModel>(this,
                data: new UploadRequest(device, groupTag),
                cancellation: ct);
        }
        catch (Exception ex)
        {
            await StatusMessage.UpdateAsync(_ => $"❌ Upload error: {ex.Message}", ct);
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
