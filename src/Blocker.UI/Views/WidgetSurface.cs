using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Blocker.UI.Controls;
using Blocker.UI.Sdk;

namespace Blocker.UI.Views;

/// <summary>The rounded surface of a widget. An ink surface switches everything on it to the dark palette.</summary>
internal sealed class WidgetSurface : ThemeVariantScope
{
    public static readonly StyledProperty<UiSurface> SurfaceProperty = AvaloniaProperty.Register<WidgetSurface, UiSurface>(nameof(Surface));

    private readonly Border _card = new();

    static WidgetSurface()
    {
        SurfaceProperty.Changed.AddClassHandler<WidgetSurface>((surface, _) => surface.Paint());
        ContentProperty.Changed.AddClassHandler<WidgetSurface>((surface, e) => surface._card.Child = e.GetNewValue<Control?>());
    }

    public WidgetSurface()
    {
        Child = _card;
        _ = _card.Bind(ThemeProperty, _card.GetResourceObservable("Blocker.Widget"));
        Paint();
    }

    public static readonly StyledProperty<Control?> ContentProperty = AvaloniaProperty.Register<WidgetSurface, Control?>(nameof(Content));

    public UiSurface Surface
    {
        get => GetValue(SurfaceProperty);
        set => SetValue(SurfaceProperty, value);
    }

    [Avalonia.Metadata.Content]
    public Control? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    private void Paint()
    {
        RequestedThemeVariant = Surface == UiSurface.Ink ? ThemeVariant.Dark : ThemeVariant.Default;
        Glass.SetMaterial(_card, Surface switch { UiSurface.Ink => GlassMaterial.Ink, UiSurface.Mist => GlassMaterial.Mist, _ => GlassMaterial.Paper });
        _ = _card.Bind(Border.BackgroundProperty, _card.GetResourceObservable(Surface == UiSurface.Mist ? "Blocker.Mist" : "Blocker.Paper"));
    }
}
