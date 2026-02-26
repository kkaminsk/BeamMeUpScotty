using Windows.ApplicationModel.DataTransfer;

namespace BeamMeUpScotty.Presentation;

public sealed partial class MainPage : Page
{
    public MainModel ViewModel { get; }

    public MainPage()
    {
        ViewModel = App.Services.GetRequiredService<MainModel>();
        this.InitializeComponent();
        this.DataContext = ViewModel;
    }

    private void CopyToClipboard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string value && !string.IsNullOrEmpty(value))
        {
            var dp = new DataPackage();
            dp.SetText(value);
            Clipboard.SetContent(dp);
        }
    }
}
