# Proposal: Migrate from Uno Platform to WinUI 3

## Summary

Replace the Uno Platform project structure with a standard WinUI 3 / Windows App SDK project. BeamMeUpScotty targets Windows only — Uno's cross-platform abstraction adds complexity, build overhead, and dependency weight without benefit.

## Current State

- **Project SDK:** `Uno.Sdk` with `UnoSingleProject=true`
- **Target Framework:** `net10.0-windows10.0.26100`
- **UnoFeatures:** Material, Dsp, Hosting, Toolkit, Logging, MVUX, Configuration, HttpKiota, Serialization, Localization, Navigation, ThemeService, SkiaRenderer, AuthenticationMsal, MediaPlayerElement
- **Uno-specific APIs used throughout:**
  - `INavigator` / `Qualifiers.ClearBackStack` for navigation
  - `IState<T>` / `State<T>.Value()` / `State<T>.Empty()` (MVUX pattern)
  - `Uno.Toolkit.UI` controls in XAML
  - `Uno.Resizetizer` for app icons/splash
  - `ReactiveViewModelMappings` / `ViewMap` / `RouteMap` for route registration
  - Material theme resources (`FilledButtonStyle`, `HeadlineSmall`, `BodyMedium`, etc.)
  - `UseToolkitNavigation()`, `UseLocalization()`, `UseConfiguration()`, `UseHttp()` host extensions
- **File:** `BeamMeUpScotty.csproj` — uses `<Project Sdk="Uno.Sdk">`

## Proposed Change

Convert to a standard WinUI 3 packaged or unpackaged desktop app using Microsoft.WindowsAppSDK.

### New Project Structure

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0-windows10.0.26100</TargetFramework>
    <UseWinUI>true</UseWinUI>
    <WindowsPackageType>None</WindowsPackageType> <!-- unpackaged for sideload -->
    <RuntimeIdentifiers>win-x64;win-arm64</RuntimeIdentifiers>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.WindowsAppSDK" Version="1.7.*" />
    <PackageReference Include="Microsoft.Windows.SDK.BuildTools" Version="10.0.26100.*" />
    <PackageReference Include="CommunityToolkit.Mvvm" Version="8.*" />
    <PackageReference Include="Microsoft.Graph" Version="5.*" />
    <PackageReference Include="Microsoft.Identity.Client" Version="4.*" />
    <PackageReference Include="System.Security.Cryptography.ProtectedData" Version="9.*" />
    <PackageReference Include="Microsoft.Extensions.Hosting" Version="9.*" />
    <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="9.*" />
  </ItemGroup>
</Project>
```

## Implementation Details

### Files to Delete
- `GlobalUsings.cs` (Uno-specific global usings — recreate for WinUI)
- `Styles/ColorPaletteOverride.json` (Material DSP tokens)
- All `Strings/*/Resources.resw` (rebuild with standard x:Uid or keep if compatible)

### Files to Rewrite

| File | Change |
|------|--------|
| `BeamMeUpScotty.csproj` | Replace `Uno.Sdk` → `Microsoft.NET.Sdk`, remove all UnoFeatures, add WinUI 3 packages |
| `App.xaml` | Remove Uno Material resource dictionaries, use WinUI 3 default or WinUI Community Toolkit styles |
| `App.xaml.cs` | Replace `this.CreateBuilder(args).UseToolkitNavigation()...` host builder with standard `Microsoft.Extensions.Hosting` + manual Frame navigation |
| `Presentation/Shell.xaml` | Remove `utu:` Uno Toolkit namespace, replace with standard NavigationView or Frame |
| `Presentation/MainPage.xaml` | Remove `utu:` namespace, replace `StaticResource FilledButtonStyle` with WinUI 3 equivalents, replace Uno converters |
| `Presentation/SetupPage.xaml` | Same XAML cleanup |
| `Presentation/UploadProgressPage.xaml` | Same XAML cleanup |
| All `*Model.cs` files | Replace MVUX `IState<T>` pattern → CommunityToolkit.Mvvm (see proposal `adopt-mvvm-toolkit.md`) |
| `App.xaml.cs` navigation | Replace `INavigator` / `ViewMap` / `RouteMap` with `Frame.Navigate()` and a simple navigation service |

### Navigation Replacement

Current Uno navigation:
```csharp
await _navigator.NavigateViewModelAsync<MainModel>(this, qualifier: Qualifiers.ClearBackStack, cancellation: ct);
```

Replace with a simple `INavigationService`:
```csharp
public interface INavigationService
{
    void NavigateTo<TPage>() where TPage : Page;
    void NavigateTo<TPage>(object parameter) where TPage : Page;
    void ClearBackStack();
}
```

### Theme/Styling

Replace Material theme with WinUI 3 built-in styles or [WinUI 3 Gallery](https://github.com/microsoft/WinUI-Gallery) patterns:
- `FilledButtonStyle` → default `Button` style (WinUI 3 already uses filled buttons by default) or `AccentButtonStyle`
- `HeadlineSmall`, `BodyMedium`, `LabelLarge` → `TitleTextBlockStyle`, `BodyTextBlockStyle`, `CaptionTextBlockStyle`
- `SurfaceVariantBrush`, `OnSurfaceVariantBrush` → `CardBackgroundFillColorDefaultBrush`, `TextFillColorSecondaryBrush`

### DI Setup (App.xaml.cs)

```csharp
protected override void OnLaunched(LaunchActivatedEventArgs args)
{
    var services = new ServiceCollection();
    services.AddSingleton<ICredentialStore, CredentialStore>();
    services.AddSingleton<IHardwareHashService, HardwareHashService>();
    services.AddSingleton<IAudioService, AudioService>();
    services.AddSingleton<IGraphService, GraphService>();
    services.AddSingleton<IAppRegistrationService, AppRegistrationService>();
    services.AddSingleton<INavigationService, NavigationService>();
    
    _serviceProvider = services.BuildServiceProvider();
    
    m_window = new MainWindow();
    m_window.Activate();
}
```

## Acceptance Criteria

- [ ] Project builds with `Microsoft.NET.Sdk` and `<UseWinUI>true</UseWinUI>`
- [ ] No Uno NuGet packages remain in the project
- [ ] All pages render correctly with WinUI 3 native controls
- [ ] Navigation between Setup → Main → UploadProgress works
- [ ] DI container resolves all services
- [ ] App icon and window sizing preserved
- [ ] App runs unpackaged (no MSIX required for dev)
- [ ] Publish profiles (`win-x64`, `win-arm64`) still produce working executables

## Estimated Effort

**Large — 3-5 days**

This is a foundational rewrite. Every XAML file, the project file, `App.xaml.cs`, and the navigation system all change. Should be done first (or simultaneously with `adopt-mvvm-toolkit.md`) since all other proposals build on the new structure.

## Dependencies

- Must be done in parallel with or before [adopt-mvvm-toolkit.md](adopt-mvvm-toolkit.md)
- All other proposals assume WinUI 3 project structure
