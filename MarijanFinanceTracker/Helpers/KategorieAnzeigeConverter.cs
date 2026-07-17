using System;
using System.Globalization;
using System.Windows.Data;

namespace MarijanFinanceTracker.Helpers;

public class KategorieAnzeigeConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object parameter, CultureInfo culture) =>
        value is string kategorie ? KategorieHelper.AnzeigeName(kategorie) : value ?? string.Empty;

    public object ConvertBack(object? value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
