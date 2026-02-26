namespace BeamMeUpScotty.Presentation;

public sealed partial class UploadProgressPage : Page
{
    public UploadProgressModel ViewModel { get; }

    public UploadProgressPage()
    {
        ViewModel = App.Services.GetRequiredService<UploadProgressModel>();
        this.InitializeComponent();
        this.DataContext = ViewModel;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is UploadRequest request)
        {
            _ = ViewModel.StartUploadAsync(request);
        }
    }
}
