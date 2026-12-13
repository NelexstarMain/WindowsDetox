using Avalonia.Animation.Easings;

namespace Blocker.UI.Controls;

/// <summary>The easing of <see cref="Motion.Spring(double)"/>, for animations and transitions of spatial properties.</summary>
public sealed class SpringEase : Easing
{
    /// <inheritdoc />
    public override double Ease(double progress) => Motion.Spring(progress);
}
