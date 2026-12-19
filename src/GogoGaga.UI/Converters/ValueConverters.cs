using System.Globalization;
using System.Windows;
using System.Windows.Data;
using GogoGaga.Domain;
using GogoGaga.Domain.Enums;
using GogoGaga.UI.Controls;

namespace GogoGaga.UI.Converters;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool b = value is bool flag && flag;
        if (parameter?.ToString() == "Invert") b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v && v == Visibility.Visible;
}

public sealed class NullOrEmptyToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool hasValue = value is string s ? !string.IsNullOrWhiteSpace(s) : value != null;
        if (parameter?.ToString() == "Invert") hasValue = !hasValue;
        return hasValue ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class StringEmptyToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool isEmpty = value is not string s || string.IsNullOrEmpty(s);
        if (parameter?.ToString() == "Invert") isEmpty = !isEmpty;
        return isEmpty ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class EyeStyleDisplayNameConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is EyeStyle style ? EyeStyleRegistry.GetDisplayName(style) : value?.ToString() ?? string.Empty;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => EyeStyleRegistry.TryParseStyle(value?.ToString(), out var style) ? style : EyeStyle.Vayli;
}

public sealed class EnumDisplayNameConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        EyeStyle es => EyeStyleRegistry.GetDisplayName(es),
        EdgeLightEffect ef => EdgeLightAnimationService.GetEffectDisplayName(ef),
        EdgeLightSpeed sp => EdgeLightAnimationService.GetSpeedDisplayName(sp),
        EdgeLightTrigger tr => EdgeLightAnimationService.GetTriggerDisplayName(tr),
        null => string.Empty,
        _ => value.ToString() ?? string.Empty
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
