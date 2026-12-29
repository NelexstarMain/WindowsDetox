using Avalonia;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Blocker.UI.Controls;

namespace Blocker.UI.Render;

/// <summary>The application the renders run in: the same theme, shared resources and motion resources as <c>Blocker.UI.App</c>.</summary>
internal sealed class RenderApp : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Light;
        Styles.Add(new StyleInclude(BlockerTheme.ThemeUri) { Source = BlockerTheme.ThemeUri });
        Uri shared = new("avares://Blocker.UI/Resources/Shared.axaml", UriKind.Absolute);
        Styles.Add(new StyleInclude(shared) { Source = shared });
        Motion.Apply(Resources);
        KeyShortcuts.Register();
        Blocker.UI.Behaviors.SmoothScroll.Register();
    }
}
