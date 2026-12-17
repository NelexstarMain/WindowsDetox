using Avalonia;
using Avalonia.Markup.Xaml.Styling;

namespace Blocker.UI.Controls;

/// <summary>Loads the Blocker styles (Fluent dark theme plus the industrial overrides).</summary>
public static class BlockerTheme
{
    /// <summary>Gets the <c>avares</c> URI of <c>Themes/Blocker.axaml</c>, for a <c>StyleInclude</c> in <c>App.axaml</c>.</summary>
    public static Uri ThemeUri { get; } = new("avares://Blocker.UI.Controls/Themes/Blocker.axaml", UriKind.Absolute);

    /// <summary>Adds the theme to the application styles when no <c>Blocker.Accent</c> resource is visible yet.</summary>
    public static void EnsureApplied()
    {
        Application? app = Application.Current;
        if (app is null || app.TryGetResource("Blocker.Accent", app.ActualThemeVariant, out _))
        {
            return;
        }

        app.Styles.Add(new StyleInclude(ThemeUri) { Source = ThemeUri });
    }
}
