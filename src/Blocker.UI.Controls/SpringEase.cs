using System.Windows;
using System.Windows.Media.Animation;

namespace Blocker.UI.Controls;

/// <summary>The easing function of <see cref="Motion.Spring"/>, for storyboards and animations of spatial properties.</summary>
public sealed class SpringEase : EasingFunctionBase
{
    /// <inheritdoc />
    protected override double EaseInCore(double normalizedTime) => Motion.Spring(normalizedTime);

    /// <inheritdoc />
    protected override Freezable CreateInstanceCore() => new SpringEase();
}
