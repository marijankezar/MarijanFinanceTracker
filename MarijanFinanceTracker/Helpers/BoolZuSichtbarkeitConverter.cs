using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace MarijanFinanceTracker.Helpers;

// Wandelt bool in Visibility um; ConverterParameter "Invert" kehrt die Logik um
public class BoolZuSichtbarkeitConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool istWahr = value is bool b && b;
        if (string.Equals(parameter as string, "Invert", StringComparison.OrdinalIgnoreCase))
            istWahr = !istWahr;
        return istWahr ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
