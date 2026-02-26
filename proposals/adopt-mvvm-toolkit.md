# Proposal: Adopt CommunityToolkit.Mvvm (Replace MVUX)

## Summary

Replace the Uno-specific MVUX reactive pattern with CommunityToolkit.Mvvm, the standard MVVM library for .NET desktop/mobile apps. MVUX is tightly coupled to Uno Platform and will be removed as part of the WinUI 3 migration.

## Current State

All view models use the MVUX pattern with:
- `partial record` classes
- `IState<T>` / `State<T>.Value()` / `State<T>.Empty()` for reactive state
- `UpdateAsync()` to push state changes
- `await` on state objects to read current values (e.g., `var device = await DeviceInfo;`)
- `ValueTask` command methods discovered by convention

### Affected Files

| File | MVUX Usage |
|------|-----------|
| `Presentation/MainModel.cs` | 7 `IState<T>` properties, 3 command methods, `await` state reads |
| `Presentation/SetupModel.cs` | 3 `IState<T>` properties, 1 command method |
| `Presentation/ShellModel.cs` | Minimal — just `INavigator` injection |
| `Presentation/UploadProgressModel.cs` | 3 `IState<T>` properties, async polling loop |

### Current Pattern Example (MainModel.cs)
```csharp
public partial record MainModel
{
    public IState<DeviceInfo> DeviceInfo => State<DeviceInfo>.Empty(this);
    public IState<string> StatusMessage => State<string>.Value(this, () => string.Empty);
    public IState<bool> IsWorking => State<bool>.Value(this, () => false);

    public async ValueTask GetHardwareInfo(CancellationToken ct)
    {
        await IsWorking.UpdateAsync(_ => true, ct);
        // ...
        await DeviceInfo.UpdateAsync(_ => info, ct);
    }
}
```

## Proposed Change

Replace with CommunityToolkit.Mvvm source generators:

```csharp
public partial class MainViewModel : ObservableObject
{
    [ObservableProperty] private DeviceInfo? _deviceInfo;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isWorking;

    [RelayCommand]
    private async Task GetHardwareInfoAsync(CancellationToken ct)
    {
        IsWorking = true;
        // ...
        DeviceInfo = info;
    }
}
```

## Implementation Details

### Package Changes

Remove: All `Uno.Extensions.Reactive.*` packages (handled by removing MVUX UnoFeature)
Add: `CommunityToolkit.Mvvm` (8.x)

### MainModel.cs → MainViewModel.cs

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

    [ObservableProperty] private DeviceInfo? _deviceInfo;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private string _tenantName = string.Empty;
    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private bool _isWorking;
    [ObservableProperty] private string _groupTag = string.Empty;
    [ObservableProperty] private string _expiryWarning = string.Empty;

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
                ? "⚠️ Hardware hash unavailable..."
                : "Hardware info retrieved successfully.";
        }
        catch (HardwareHashException ex) { StatusMessage = $"Error: {ex.Message}"; }
        catch (Exception ex) { StatusMessage = $"Unable to retrieve hardware info: {ex.Message}"; }
        finally { IsWorking = false; }
    }

    [RelayCommand]
    private async Task UploadToIntuneAsync(CancellationToken ct)
    {
        // ... same logic, using properties directly instead of await/UpdateAsync
    }
}
```

### SetupModel.cs → SetupViewModel.cs

Same pattern — replace `IState<T>` → `[ObservableProperty]`, `ValueTask` → `[RelayCommand] async Task`.

### UploadProgressModel.cs → UploadProgressViewModel.cs

Replace `IState<UploadStatus>` with `[ObservableProperty] private UploadStatus _status;` etc.

### XAML Binding Changes

Current: `{Binding StatusMessage}` (MVUX auto-generates bindings)
New: `{x:Bind ViewModel.StatusMessage, Mode=OneWay}` (compile-time bindings, better performance)

Code-behind pages need:
```csharp
public sealed partial class MainPage : Page
{
    public MainViewModel ViewModel { get; }
    
    public MainPage()
    {
        ViewModel = App.GetService<MainViewModel>();
        this.InitializeComponent();
    }
}
```

### Naming Convention

Rename `*Model.cs` → `*ViewModel.cs` to follow standard MVVM convention:
- `MainModel` → `MainViewModel`
- `SetupModel` → `SetupViewModel`
- `ShellModel` → `ShellViewModel`
- `UploadProgressModel` → `UploadProgressViewModel`

## Acceptance Criteria

- [ ] All `IState<T>` replaced with `[ObservableProperty]`
- [ ] All command methods use `[RelayCommand]` attribute
- [ ] No Uno.Extensions.Reactive references remain
- [ ] XAML bindings work with `x:Bind` or `{Binding}` to new ViewModels
- [ ] Two-way binding for GroupTag input still works
- [ ] All UI updates reflect property changes correctly
- [ ] CancellationToken support preserved on async commands

## Estimated Effort

**Medium — 2-3 days**

Mechanical transformation for the most part, but requires testing every data flow path. Should be done alongside `migrate-to-winui3.md`.

## Dependencies

- Done in parallel with [migrate-to-winui3.md](migrate-to-winui3.md)
