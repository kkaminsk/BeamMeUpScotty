using BeamMeUpScotty.Services;
using Microsoft.UI.Dispatching;
using Serilog;

namespace BeamMeUpScotty;

public partial class App : Application
{
    private Window? _mainWindow;
    public static IServiceProvider Services { get; private set; } = null!;
    public static DispatcherQueue UIDispatcher { get; private set; } = null!;

    public App()
    {
        this.InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Configure Serilog
        var logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BeamMeUpScotty", "logs", "log-.txt");

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(logPath, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14)
            .CreateLogger();

        // Build DI container
        var services = new ServiceCollection();

        // Logging
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddSerilog(dispose: true);
        });

        // Configuration
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.development.json", optional: true)
            .Build();
        services.AddSingleton<IConfiguration>(config);
        services.Configure<AppConfig>(config.GetSection("AppConfig"));

        // Services
        services.AddSingleton<ICredentialStore, CredentialStore>();
        services.AddSingleton<IHardwareHashService, HardwareHashService>();
        services.AddSingleton<IAudioService, AudioService>();
        services.AddSingleton<IGraphService, GraphService>();
        services.AddSingleton<IAppRegistrationService, AppRegistrationService>();
        services.AddSingleton<INavigationService, NavigationService>();

        // ViewModels
        services.AddTransient<MainModel>();
        services.AddTransient<SetupModel>();
        services.AddTransient<ShellModel>();
        services.AddTransient<UploadProgressModel>();

        Services = services.BuildServiceProvider();

        // Create window
        _mainWindow = new Window();
        UIDispatcher = _mainWindow.DispatcherQueue;

        var rootFrame = new Frame();
        _mainWindow.Content = rootFrame;

        var navService = Services.GetRequiredService<INavigationService>();
        navService.SetFrame(rootFrame);

        // Navigate to initial page
        var credStore = Services.GetRequiredService<ICredentialStore>();
        if (credStore.HasCredentials())
        {
            navService.NavigateTo<MainModel>();
        }
        else
        {
            navService.NavigateTo<SetupModel>();
        }

        // Resize window
        _mainWindow.AppWindow?.Resize(new Windows.Graphics.SizeInt32(427, 945));
        _mainWindow.Title = "Beam Me Up, Scotty!";
        _mainWindow.Activate();

        Log.Information("Application started");
    }

    public Window GetMainWindow() => _mainWindow!;
}
