using Avalonia;
using Avalonia.Controls;

namespace Blocker.UI.Controls.Notices;

/// <summary>A small moon that wanes with the time left: full at one, new at zero.</summary>
public sealed class MoonPhase : Control
{
    /// <summary>Identifies <see cref="Phase"/>.</summary>
    public static readonly StyledProperty<double> PhaseProperty = AvaloniaProperty.Register<MoonPhase, double>(nameof(Phase), 1);

    static MoonPhase() => AffectsRender<MoonPhase>(PhaseProperty);

    /// <summary>Gets or sets the lit share, 1 (full) to 0 (new).</summary>
    public double Phase
    {
        get => GetValue(PhaseProperty);
        set => SetValue(PhaseProperty, value);
    }
}
