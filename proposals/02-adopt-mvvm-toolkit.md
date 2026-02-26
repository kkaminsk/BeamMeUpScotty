# Proposal 02: Replace MVUX with CommunityToolkit.Mvvm

## Summary

Replace the Uno-specific MVUX (Model-View-Update eXtended) pattern with `CommunityToolkit.Mvvm`, the standard MVVM toolkit for .NET. This removes the dependency on Uno's reactive state system (`IState<T>`, `State<T>.Value()`, `UpdateAsync()`) and replaces it with source-generated `ObservableProperty` and `RelayCommand` attributes.

## Current State

All four presentation models use MVUX patterns:

### MainModel.cs
```csharp
public partial record MainModel
{
    public IState<DeviceInfo> DeviceInfo => State<DeviceInfo>.Empty(this);
    public IState<string> StatusMessage => State<string>.Value(this, () => string.Empty);
    public IState<bool> IsWorking => State<bool>.Value(this, () => false);
    public IState<string> GroupTag => State<string>.Value(this, () => string.Empty);
    // ...
    public async ValueTask GetHardwareInfo(CancellationToken ct)
    {
        await IsWorking.UpdateAsync(_ => true, ct);
        // ...
    }
}
```

### SetupModel.cs
```csharp
public partial record SetupModel
{
    public IState<string> TenantId => State<string>.Value(this, () => string.Empty);
    public IState<string> StatusMessage => State<string>.Value(this, () => "Ready");
    public IState<bool> IsWorking => State<bool>.Value(this, () => false);
    // ...
}
```

### UploadProgressModel.cs
```csharp
public partial record UploadProgressModel
{
    public IState<UploadStatus> Status => State<UploadStatus>.Value(this, () => new UploadStatus { ... });
    public IState<bool> IsComplete => State<bool>.Value(this, () => false);
    public IState<bool> HasError => State<bool>.Value(this, () => false);
    // ...
}
```

### ShellModel.cs
```csharp
public class ShellModel
{
    private readonly INavigator _navigator;
    // ...
}
```

**MVUX-specific patterns in use:**
- `IState<T>` / `State<T>.Value()` / `State<T>.Empty()` for observable properties
- `UpdateAsync(_ => newValue, ct)` for state mutations
- `await DeviceInfo` (implicit state read)
- `partial record` declarations (MVUX source generator requirement)
- `ValueTask` command methods auto-bound by MVUX conventions

## Proposed Change

Replace all MVUX patterns with CommunityToolkit.Mvvm source generators.

### Package

```xml
<PackageReference Include="CommunityToolkit.Mvvm" Version="8.*" />
```

### MainModel → MainViewModel

```csharp
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

public partial class MainViewModel : ObservableObject
{
    private readonly IHardwareHashService _hashService;
    private readonly IAudioService _audioService;
    private readonly IGraphService _graphService;
    private readonly ICredentialStore _credentialStore;
    private readonly INavigationService _navigationService;

    public MainViewModel(
        IHardwareHashService hashService,
        IAudioService audioService,
        IGraphService graphService,
        ICredentialStore credentialStore,
        INavigationService navigationService)
    {
        _hashService = hashService;
        _audioService = audioService;
        _graphService = graphService;
        _credentialStore = credentialStore;
        _navigationService = navigationService;
    }

    [ObservableProperty]
    private DeviceInfo? _deviceInfo;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private string _tenantName = string.Empty;

    [ObservableProperty]
    private bool _isConnected;

    [ObservableProperty]
    private bool _isWorking;

    [ObservableProperty]
    private string _groupTag = string.Empty;

    [ObservableProperty]
    private string _expiryWarning = string.Empty;

    [RelayCommand]
    private async Task GetHardwareInfoAsync(CancellationToken ct)
    {
        IsWorking = true;
        StatusMessage = "Retrieving hardware info...";
        _audioService.Play("retrieve");

        try
        {
            var info = await _hashService.GetHardwareHashAsync(ct);
            DeviceInfo = info;

            StatusMessage = string.IsNullOrWhiteSpace(info.HardwareHash)
                ? "⚠️ Hardware hash unavailable — this device may not support Autopilot."
                : "Hardware info retrieved successfully.";
        }
        catch (HardwareHashException ex)
        {
            StatusMessage = $"Error: {ex.Message}";
            TenantName = string.Empty;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Unable to retrieve hardware info: {ex.Message}";
            TenantName = string.Empty;
        }
        finally
        {
            IsWorking = false;
        }
    }

    [RelayCommand]
    private async Task UploadToIntuneAsync(CancellationToken ct)
    {
        // Same logic, but direct property assignment instead of UpdateAsync
    }

    public static void CopyToClipboard(string value)
    {
        var dp = new DataPackage();
        dp.SetText(value);
        Clipboard.SetContent(dp);
    }
}
```

### SetupModel → SetupViewModel

```csharp
public partial class SetupViewModel : ObservableObject
{
    [ObservableProperty] private string _tenantId = string.Empty;
    [ObservableProperty] private string _statusMessage = "Ready";
    [ObservableProperty] private bool _isWorking;

    [RelayCommand]
    private async Task SignInAndConfigureAsync(CancellationToken ct)
    {
        IsWorking = true;
        StatusMessage = "Signing in...";
        // ... same logic with direct property assignment
    }
}
```

### UploadProgressModel → UploadProgressViewModel

```csharp
public partial class UploadProgressViewModel : ObservableObject
{
    [ObservableProperty] private UploadStatus _status = new() { CurrentStep = UploadStep.Submitting };
    [ObservableProperty] private bool _isComplete;
    [ObservableProperty] private bool _hasError;

    public void Initialize(UploadRequest request)
    {
        _ = StartUploadAsync(request);
    }

    [RelayCommand]
    private async Task UploadAnotherDeviceAsync()
    {
        _navigationService.ClearBackStack();
        _navigationService.NavigateTo<MainPage>();
    }
}
```

### Pattern Mapping

| MVUX Pattern | CommunityToolkit.Mvvm Equivalent |
|---|---|
| `public partial record MainModel` | `public partial class MainViewModel : ObservableObject` |
| `IState<T> Prop => State<T>.Value(this, () => default)` | `[ObservableProperty] private T _prop = default;` |
| `IState<T> Prop => State<T>.Empty(this)` | `[ObservableProperty] private T? _prop;` |
| `await Prop.UpdateAsync(_ => value, ct)` | `Prop = value;` |
| `var val = await Prop;` | `var val = Prop;` |
| `public async ValueTask MethodName(CancellationToken ct)` | `[RelayCommand] private async Task MethodNameAsync(CancellationToken ct)` |
| MVUX auto-command binding | `Command="{Binding MethodNameCommand}"` in XAML |

### XAML Binding Updates

```xml
<!-- Before (MVUX auto-binding) -->
<Button Command="{Binding GetHardwareInfo}" />

<!-- After (RelayCommand) -->
<Button Command="{Binding GetHardwareInfoCommand}" />
```

All `Command="{Binding MethodName}"` bindings need `Command` suffix added.

## Files to Modify

| File | Change |
|---|---|
| `Presentation/MainModel.cs` → `ViewModels/MainViewModel.cs` | Full rewrite |
| `Presentation/SetupModel.cs` → `ViewModels/SetupViewModel.cs` | Full rewrite |
| `Presentation/UploadProgressModel.cs` → `ViewModels/UploadProgressViewModel.cs` | Full rewrite |
| `Presentation/ShellModel.cs` → Delete or convert to Shell code-behind | Minimal |
| `Presentation/MainPage.xaml` | Update command bindings, add `Command` suffix |
| `Presentation/SetupPage.xaml` | Update command bindings |
| `Presentation/UploadProgressPage.xaml` | Update command bindings |
| All `.xaml.cs` code-behind files | Set `DataContext` from DI |
| `BeamMeUpScotty.csproj` | Add `CommunityToolkit.Mvvm`, remove MVUX feature |

## Acceptance Criteria

- [ ] No references to `IState<T>`, `State<T>`, `UpdateAsync`, or Uno MVUX namespaces
- [ ] All ViewModels inherit from `ObservableObject`
- [ ] All commands use `[RelayCommand]` attribute
- [ ] All observable properties use `[ObservableProperty]` attribute
- [ ] UI updates reactively when properties change
- [ ] Two-way binding on `GroupTag` TextBox works
- [ ] `GetHardwareInfoCommand.IsRunning` can replace `IsWorking` (optional simplification)
- [ ] All pages function identically to before

## Estimated Effort

**Medium — 2-3 days**

The patterns have a 1:1 mapping. The main work is mechanical translation and updating XAML bindings.

## Dependencies

- **Do together with**: Proposal 01 (WinUI 3 migration)
- **Blocks**: None (other proposals work with either pattern, but MVVM Toolkit is assumed)
