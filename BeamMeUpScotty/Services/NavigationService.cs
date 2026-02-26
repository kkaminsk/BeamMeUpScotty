using System;
using System.Collections.Generic;

namespace BeamMeUpScotty.Services;

public sealed class NavigationService : INavigationService
{
    private Frame? _frame;
    private readonly IServiceProvider _serviceProvider;

    private static readonly Dictionary<Type, Type> _viewModelToPage = new()
    {
        [typeof(SetupModel)] = typeof(SetupPage),
        [typeof(MainModel)] = typeof(MainPage),
        [typeof(UploadProgressModel)] = typeof(UploadProgressPage),
    };

    public NavigationService(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public void SetFrame(Frame frame)
    {
        _frame = frame;
    }

    public void NavigateTo<TViewModel>(object? parameter = null) where TViewModel : class
    {
        if (_frame is null) return;

        if (_viewModelToPage.TryGetValue(typeof(TViewModel), out var pageType))
        {
            _frame.Navigate(pageType, parameter);
        }
    }

    public void GoBack()
    {
        if (_frame?.CanGoBack == true)
            _frame.GoBack();
    }

    public void ClearBackStack()
    {
        _frame?.BackStack.Clear();
    }
}
