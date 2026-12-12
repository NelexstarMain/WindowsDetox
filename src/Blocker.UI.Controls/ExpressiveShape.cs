namespace Blocker.UI.Controls;

/// <summary>The shape library of the visual language: smooth outlines, never pointed.</summary>
public enum ExpressiveShape
{
    /// <summary>A circle (an ellipse when the box is not square).</summary>
    Circle,

    /// <summary>A capsule with fully round ends.</summary>
    Pill,

    /// <summary>A superellipse with exponent four: a square that has been softened into a circle.</summary>
    Squircle,

    /// <summary>A circle with four soft scallops.</summary>
    Cookie4,

    /// <summary>A circle with six soft scallops.</summary>
    Cookie6,

    /// <summary>A circle with nine soft scallops.</summary>
    Cookie9,

    /// <summary>A circle with twelve soft scallops.</summary>
    Cookie12,

    /// <summary>Eight deep lobes.</summary>
    Flower,

    /// <summary>Ten rounded points.</summary>
    SoftBurst,

    /// <summary>Round top corners, a small radius at the bottom.</summary>
    Arch,

    /// <summary>An organic, slightly irregular blob.</summary>
    Blob,
}
