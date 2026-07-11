using System.Windows;

namespace MarijanFinanceTracker;

public partial class App : Application
{
    public static void WechsleTheme(bool isDark)
    {
        var dict = new System.Windows.ResourceDictionary();
        string theme = isDark ? "DarkTheme" : "LightTheme";
        dict.Source = new System.Uri($"Themes/{theme}.xaml", System.UriKind.Relative);

        var merged = Current.Resources.MergedDictionaries;
        merged.Clear();
        merged.Add(dict);
    }
}
