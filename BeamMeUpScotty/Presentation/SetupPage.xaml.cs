namespace BeamMeUpScotty.Presentation;

public sealed partial class SetupPage : Page
{
    public SetupModel ViewModel { get; }

    public SetupPage()
    {
        ViewModel = App.Services.GetRequiredService<SetupModel>();
        this.InitializeComponent();
        this.DataContext = ViewModel;
    }
}
