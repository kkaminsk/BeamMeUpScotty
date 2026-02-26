# Proposal 01: Migrate from Uno Platform to WinUI 3

## Summary

Replace the Uno Platform project structure with a plain WinUI 3 / Windows App SDK project. Since BeamMeUpScotty targets Windows only, the Uno abstraction layer adds unnecessary complexity, dependency weight, and build time. A native WinUI 3 project will be simpler, faster to build, and easier to maintain.

## Current State

The project uses `Uno.Sdk` with extensive UnoFeatures:

```xml
<Project Sdk="Uno.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net10.0-windows10.0.26100</TargetFrameworks>
    <UnoFeatures>
      Material; Dsp; Hosting; Toolkit; Logging; MVUX; Configuration;
      HttpKiota; Serialization; Localization; Navigation; ThemeService;
      SkiaRenderer; AuthenticationMsal; MediaPlayerElement;
    </UnoFeatures>
  </PropertyGroup>
</Project>
```

This pulls in ~40+ Uno NuGet packages (Uno.Extensions.*, Uno.Material, Uno.Toolkit, Uno.WinUI, etc.) even though the app only runs on Windows.

Key Uno-specific dependencies used in code:
- **Navigation**: `INavigator`, `Qualifiers.ClearBackStack`, `ReactiveViewModelMappings`, `ViewMap`, `RouteMap` (in `App.xaml.cs`)
- **MVUX**: `IState<T>`, `State<T>.Value()`, `State<T>.Empty()`, `UpdateAsync()` (all models)
- **Hosting**: `this.CreateBuilder()`, `UseToolkitNavigation()`, host configuration pattern
- **Toolkit**: `utu:` namespace in XAML, `Uno.Toolkit.UI`
- **Material theme**: `StaticResource FilledButtonStyle`, Material design tokens
- **Resizetizer**: `UnoIcon`, `UnoSplashScreen`, `SetWindowIcon()`
- **Localization**: `UseLocalization()`, `.resw` files in `Strings/`

## Proposed Change

Create a new WinUI 3 / Windows App SDK project (`Microsoft.NET.Sdk`) replacing the Uno SDK project entirely.

### New Project File

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0-windows10.0.26100</TargetFramework>
    <UseWinUI>true</UseWinUI>
    <WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>
    <WindowsPackageType>None</WindowsPackageType>
    <ApplicationManifest>app.manifest</ApplicationManifest>
    <Platforms>x64;x86;ARM64</Platforms>
    <RuntimeIdentifiers>win-x64;win-x86;win-arm64</RuntimeIdentifiers>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.WindowsAppSDK" Version="1.7.*" />
    <PackageReference Include="Microsoft.Windows.SDK.BuildTools" Version="10.0.26100.*" />
    <PackageReference Include="CommunityToolkit.Mvvm" Version="8.*" />
    <PackageReference Include="Microsoft.Extensions.Hosting" Version="10.*" />
    <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="10.*" />
    <PackageReference Include="Microsoft.Graph" Version="5.*" />
    <PackageReference Include="Microsoft.Identity.Client" Version="4.*" />
    <PackageReference Include="System.Security.Cryptography.ProtectedData" Version="10.*" />
  </ItemGroup>
</Project>
```

### Replacement Strategy

| Uno Feature | WinUI 3 Replacement |
|---|---|
| `Uno.Sdk` | `Microsoft.NET.Sdk` + `UseWinUI` |
| Uno Navigation (`INavigator`, routes) | Manual Frame navigation or WinUI `Frame.Navigate()` |
| Uno MVUX (`IState<T>`) | CommunityToolkit.Mvvm (see proposal 02) |
| Uno Material theme | WinUI 3 built-in styles or WinUI 3 Gallery styles |
| Uno Toolkit (`utu:`) | Native WinUI controls |
| Uno Hosting builder pattern | `Microsoft.Extensions.Hosting` directly |
| Uno Resizetizer | Manual asset pipeline or `.ico` + `Package.appxmanifest` |
| Uno Localization | Standard `.resw` with `x:Uid` (already WinUI-compatible) |
| `UnoSplashScreen` | `SplashScreen` in `Package.appxmanifest` or unpackaged startup |
| `MainWindow.UseStudio()` | Remove (Uno dev tool) |

### Implementation Details

#### Files to Create/Modify

1. **`BeamMeUpScotty.csproj`** — Complete rewrite (see above)
2. **`App.xaml`** — Remove Uno Material/Toolkit resource dictionaries, use WinUI defaults
3. **`App.xaml.cs`** — Replace Uno builder pattern with standard WinUI startup:
   ```csharp
   public partial class App : Application
   {
       private readonly IHost _host;

       public App()
       {
           InitializeComponent();
           _host = Host.CreateDefaultBuilder()
               .ConfigureServices((ctx, services) =>
               {
                   services.AddSingleton<ICredentialStore, CredentialStore>();
                   services.AddSingleton<IHardwareHashService, HardwareHashService>();
                   services.AddSingleton<IAudioService, AudioService>();
                   services.AddSingleton<IGraphService, GraphService>();
                   services.AddSingleton<IAppRegistrationService, AppRegistrationService>();
                   // ViewModels
                   services.AddTransient<MainViewModel>();
                   services.AddTransient<SetupViewModel>();
                   services.AddTransient<UploadProgressViewModel>();
               })
               .Build();
       }

       protected override void OnLaunched(LaunchActivatedEventArgs args)
       {
           m_window = new MainWindow();
           m_window.Activate();
       }
   }
   ```
4. **`MainWindow.xaml`** — New window with `Frame` for navigation (replaces `Shell.xaml`)
5. **All XAML pages** — Remove `utu:` namespace references, replace Uno-specific styles with WinUI equivalents
6. **`Styles/ColorPaletteOverride.xaml`** — Convert from Uno Material DSP format to standard WinUI `ResourceDictionary`
7. **`GlobalUsings.cs`** — Remove Uno-specific usings
8. **Delete**: Uno-generated files, `Styles/ColorPaletteOverride.json` (DSP file)

#### Navigation Replacement

Replace Uno's route-based navigation with a simple navigation service:

```csharp
public interface INavigationService
{
    void NavigateTo<TPage>(object? parameter = null) where TPage : Page;
    void GoBack();
    void ClearBackStack();
}

public class NavigationService : INavigationService
{
    private Frame? _frame;
    public void Initialize(Frame frame) => _frame = frame;

    public void NavigateTo<TPage>(object? parameter = null) where TPage : Page
        => _frame?.Navigate(typeof(TPage), parameter);

    public void GoBack() => _frame?.GoBack();

    public void ClearBackStack()
    {
        _frame?.BackStack.Clear();
    }
}
```

#### Theme/Styling

Replace Uno Material styles with WinUI 3 built-in equivalents:
- `FilledButtonStyle` → WinUI `AccentButtonStyle` or custom
- Material typography tokens (`HeadlineSmall`, `BodyMedium`, etc.) → WinUI `TitleTextBlockStyle`, `BodyTextBlockStyle`, etc.
- `SurfaceVariantBrush`, `OnSurfaceVariantBrush` → WinUI theme resources like `CardBackgroundFillColorDefaultBrush`

### Migration Order

1. Create new `.csproj` with WinUI 3 SDK
2. Set up `App.xaml.cs` with DI host (no Uno builder)
3. Create `MainWindow.xaml` with Frame
4. Create `NavigationService`
5. Port all XAML pages (removing Uno-specific markup)
6. Port all ViewModels to MVVM Toolkit (parallel with proposal 02)
7. Update themes/styles
8. Remove all Uno packages and references
9. Verify build and test

## Acceptance Criteria

- [ ] Project builds with `Microsoft.NET.Sdk` (not `Uno.Sdk`)
- [ ] No Uno NuGet packages in dependency tree
- [ ] All pages render correctly with WinUI 3 native controls
- [ ] Navigation between Setup → Main → UploadProgress works
- [ ] DI container provides all services correctly
- [ ] App window resizes to 427×945 on launch
- [ ] Localization still works via `.resw` files
- [ ] Build time reduced compared to Uno build
- [ ] App icon and splash screen display correctly

## Estimated Effort

**Large — 3-5 days**

This is the foundational change that most other proposals depend on. It touches every file in the project. Should be done first (or simultaneously with proposal 02, since MVVM Toolkit migration is tightly coupled).

## Dependencies

- **Blocks**: Proposals 02, 06, 08 (they assume WinUI 3 project structure)
- **Parallel with**: Proposal 02 (MVVM Toolkit migration — do together)

## Risks

- Material Design look-and-feel will change to WinUI 3 Fluent Design (acceptable per decision)
- Uno-specific XAML converters (`TrueToVisible`, `NullToCollapsed`, `EmptyOrNullToCollapsed`) need manual equivalents or `CommunityToolkit.WinUI.Converters`
- Audio playback via `MediaPlayerElement` needs replacement with `MediaPlayer` API directly
