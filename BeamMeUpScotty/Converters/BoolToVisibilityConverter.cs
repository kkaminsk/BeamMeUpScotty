using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace BeamMeUpScotty.Converters;

public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => value is Visibility.Visible;
}

public class BoolToCollapsedConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => value is Visibility.Collapsed;
}

public class NullToCollapsedConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is null ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}

public class EmptyOrNullToCollapsedConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => string.IsNullOrWhiteSpace(value as string) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}

public class StepToIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var currentStep = value as string ?? string.Empty;
        var targetStep = parameter as string ?? string.Empty;

        // Compare step order: Submitting < Processing < Verifying < Complete
        var steps = new[] { "Submitting", "Processing", "Verifying", "Complete" };
        var currentIndex = Array.IndexOf(steps, currentStep);
        var targetIndex = Array.IndexOf(steps, targetStep);

        if (currentIndex > targetIndex)
            return "\uE73E"; // Checkmark - completed
        if (currentIndex == targetIndex)
            return "\uE768"; // In progress
        return "\uE739"; // Not started (circle)
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
