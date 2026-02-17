using System.Diagnostics.CodeAnalysis;
using BeamMeUpScotty.Services;
using Uno.Resizetizer;

namespace BeamMeUpScotty;

public partial class App : Application
{
    public App()
    {
        this.InitializeComponent();
    }

    protected Window? MainWindow { get; private set; }
    protected IHost? Host { get; private set; }

    [SuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "Uno.Extensions APIs are used in a way that is safe for trimming in this template context.")]
    protected async override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var builder = this.CreateBuilder(args)
            .UseToolkitNavigation()
            .Configure(host => host
#if DEBUG
                .UseEnvironment(Environments.Development)
#endif
                .UseLogging(configure: (context, logBuilder) =>
                {
                    logBuilder
                        .SetMinimumLevel(
                            context.HostingEnvironment.IsDevelopment() ?
                                LogLevel.Information :
                                LogLevel.Warning)
                        .CoreLogLevel(LogLevel.Warning);
                }, enableUnoLogging: true)
                .UseConfiguration(configure: configBuilder =>
                    configBuilder
                        .EmbeddedSource<App>()
                        .Section<AppConfig>()
                )
                .UseLocalization()
                .UseHttp((context, services) =>
                {
#if DEBUG
                    services.AddTransient<DelegatingHandler, DebugHttpHandler>();
#endif
                })
                .ConfigureServices((context, services) =>
                {
                    services.AddSingleton<ICredentialStore, CredentialStore>();
                    services.AddSingleton<IHardwareHashService, HardwareHashService>();
                    services.AddSingleton<IAudioService, AudioService>();
                    services.AddSingleton<IGraphService, GraphService>();
                    services.AddSingleton<IAppRegistrationService, AppRegistrationService>();
                })
                .UseNavigation(ReactiveViewModelMappings.ViewModelMappings, RegisterRoutes)
            );
        MainWindow = builder.Window;

#if DEBUG
        MainWindow.UseStudio();
#endif
        MainWindow.SetWindowIcon();

        // Resize window to 1/3 default width (~427px)
        if (MainWindow.AppWindow is not null)
        {
            MainWindow.AppWindow.Resize(new Windows.Graphics.SizeInt32(427, 945));
        }

        Host = await builder.NavigateAsync<Shell>();
    }

    private static void RegisterRoutes(IViewRegistry views, IRouteRegistry routes)
    {
        views.Register(
            new ViewMap(ViewModel: typeof(ShellModel)),
            new ViewMap<SetupPage, SetupModel>(),
            new ViewMap<MainPage, MainModel>(),
            new ViewMap<UploadProgressPage, UploadProgressModel>()
        );

        routes.Register(
            new RouteMap("", View: views.FindByViewModel<ShellModel>(),
                Nested:
                [
                    new("Setup", View: views.FindByViewModel<SetupModel>()),
                    new("Main", View: views.FindByViewModel<MainModel>(), IsDefault: true),
                    new("Upload", View: views.FindByViewModel<UploadProgressModel>()),
                ]
            )
        );
    }
}
