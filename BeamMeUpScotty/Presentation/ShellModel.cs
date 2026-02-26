using CommunityToolkit.Mvvm.ComponentModel;

namespace BeamMeUpScotty.Presentation;

public partial class ShellModel : ObservableObject
{
    private readonly INavigationService _navigationService;

    public ShellModel(INavigationService navigationService)
    {
        _navigationService = navigationService;
    }
}
