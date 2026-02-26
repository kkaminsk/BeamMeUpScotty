using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using BeamMeUpScotty.Models;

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
        if (value is not UploadStep currentStep) return "\uE739";
        var targetStepName = parameter as string ?? string.Empty;

        var targetStep = targetStepName switch
        {
            "Processing" => UploadStep.Processing,
            "Verifying" => UploadStep.Verifying,
            _ => UploadStep.Submitting
        };

        if (currentStep > targetStep)
            return "\uE73E"; // Checkmark
        if (currentStep == targetStep)
            return "\uE768"; // In progress
        return "\uE739"; // Not started
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
