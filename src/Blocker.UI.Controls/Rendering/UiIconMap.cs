using System.Collections.Frozen;
using System.Windows.Media;
using Blocker.UI.Sdk;
using Wpf.Ui.Controls;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Maps the curated <see cref="UiIcon"/> set to Fluent system symbols and to the rounded expressive icon art.</summary>
public static class UiIconMap
{
    /// <summary>Gets the WPF-UI symbol for <paramref name="icon"/>.</summary>
    /// <param name="icon">The curated icon.</param>
    /// <returns>The matching symbol.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="icon"/> is not a defined value.</exception>
    public static SymbolRegular ToSymbol(UiIcon icon) => icon switch
    {
        UiIcon.Clock => SymbolRegular.Clock24,
        UiIcon.Timer => SymbolRegular.Timer24,
        UiIcon.Shield => SymbolRegular.Shield24,
        UiIcon.Lock => SymbolRegular.LockClosed24,
        UiIcon.Unlock => SymbolRegular.LockOpen24,
        UiIcon.Play => SymbolRegular.Play24,
        UiIcon.Pause => SymbolRegular.Pause24,
        UiIcon.Stop => SymbolRegular.Stop24,
        UiIcon.Warning => SymbolRegular.Warning24,
        UiIcon.Info => SymbolRegular.Info24,
        UiIcon.Checkmark => SymbolRegular.Checkmark24,
        UiIcon.Dismiss => SymbolRegular.Dismiss24,
        UiIcon.Settings => SymbolRegular.Settings24,
        UiIcon.Chart => SymbolRegular.DataBarVertical24,
        UiIcon.Calendar => SymbolRegular.Calendar24,
        UiIcon.Apps => SymbolRegular.Apps24,
        UiIcon.Globe => SymbolRegular.Globe24,
        UiIcon.Plug => SymbolRegular.PlugConnected24,
        UiIcon.Flame => SymbolRegular.Fire24,
        UiIcon.Leaf => SymbolRegular.LeafTwo24,
        UiIcon.Target => SymbolRegular.Target24,
        UiIcon.Star => SymbolRegular.Star24,
        UiIcon.Heart => SymbolRegular.Heart24,
        UiIcon.Book => SymbolRegular.Book24,
        UiIcon.Code => SymbolRegular.Code24,
        UiIcon.Music => SymbolRegular.MusicNote124,
        UiIcon.Game => SymbolRegular.Games24,
        UiIcon.Moon => SymbolRegular.WeatherMoon24,
        UiIcon.Sun => SymbolRegular.WeatherSunny24,
        UiIcon.Coffee => SymbolRegular.DrinkCoffee24,
        UiIcon.Folder => SymbolRegular.Folder24,
        UiIcon.Trophy => SymbolRegular.Trophy24,
        UiIcon.Edit => SymbolRegular.Edit24,
        UiIcon.Copy => SymbolRegular.Copy24,
        UiIcon.Delete => SymbolRegular.Delete24,
        _ => throw new ArgumentOutOfRangeException(nameof(icon), icon, null),
    };

    /// <summary>Gets the rounded icon art for <paramref name="icon"/>.</summary>
    /// <param name="icon">The curated icon.</param>
    /// <returns>The art with its outline and filled geometry on a 24 by 24 grid.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="icon"/> is not a defined value.</exception>
    public static IconArt ToArt(UiIcon icon) =>
        Art.TryGetValue(icon, out IconArt? art) ? art : throw new ArgumentOutOfRangeException(nameof(icon), icon, null);

    /// <summary>Gets the geometry of <paramref name="icon"/> to fill with the foreground brush.</summary>
    /// <param name="icon">The curated icon.</param>
    /// <param name="filled"><see langword="true"/> for the filled (selected) variant, <see langword="false"/> for the outline.</param>
    /// <returns>A frozen geometry inside the 24 by 24 grid.</returns>
    public static Geometry ToGeometry(UiIcon icon, bool filled) => filled ? ToArt(icon).Filled : ToArt(icon).Outline;

    private static readonly FrozenDictionary<UiIcon, IconArt> Art = new Dictionary<UiIcon, IconArt>
    {
        [UiIcon.Clock] = new IconArt(
            "M3 12 A9 9 0 1 0 21 12 A9 9 0 1 0 3 12 Z",
            "",
            "M12 7.5 L12 11.01 A1.8 1.8 0 0 0 12.84 12.53 L15.5 14.2",
            ""),
        [UiIcon.Timer] = new IconArt(
            "M4.5 13.5 A7.5 7.5 0 1 0 19.5 13.5 A7.5 7.5 0 1 0 4.5 13.5 Z",
            "M12 3.5 L12 6 M9.5 3.5 L14.5 3.5",
            "M12 13.5 L14.4 10.8",
            ""),
        [UiIcon.Shield] = new IconArt(
            "M12 3.2 L18.8 5.7 Q20 6.1 20 7.3 V11.5 C20 15.8 16.7 19 12.6 20.7 Q12 20.95 11.4 20.7 C7.3 19 4 15.8 4 11.5 V7.3 Q4 6.1 5.2 5.7 Z",
            "",
            "",
            "M10.6 11.6 A1.4 1.4 0 1 0 13.4 11.6 A1.4 1.4 0 1 0 10.6 11.6 Z"),
        [UiIcon.Lock] = new IconArt(
            "M8 10 H16 A3 3 0 0 1 19 13 V17.5 A3 3 0 0 1 16 20.5 H8 A3 3 0 0 1 5 17.5 V13 A3 3 0 0 1 8 10 Z",
            "M8.5 10 V7.5 A3.5 3.5 0 0 1 15.5 7.5 V10",
            "",
            "M10.6 15.2 A1.4 1.4 0 1 0 13.4 15.2 A1.4 1.4 0 1 0 10.6 15.2 Z"),
        [UiIcon.Unlock] = new IconArt(
            "M8 10 H16 A3 3 0 0 1 19 13 V17.5 A3 3 0 0 1 16 20.5 H8 A3 3 0 0 1 5 17.5 V13 A3 3 0 0 1 8 10 Z",
            "M8.5 10 V7.5 A3.5 3.5 0 0 1 15.2 6.2",
            "",
            "M10.6 15.2 A1.4 1.4 0 1 0 13.4 15.2 A1.4 1.4 0 1 0 10.6 15.2 Z"),
        [UiIcon.Play] = new IconArt(
            "M11.65 7.41 A2.4 2.4 0 0 0 8 9.46 L8 14.54 A2.4 2.4 0 0 0 11.65 16.59 L15.82 14.05 A2.4 2.4 0 0 0 15.82 9.95 Z",
            "",
            "",
            ""),
        [UiIcon.Pause] = new IconArt(
            "",
            "M8.5 6 L8.5 18 M15.5 6 L15.5 18",
            "",
            ""),
        [UiIcon.Stop] = new IconArt(
            "M9.1 5.5 H14.9 A3.6 3.6 0 0 1 18.5 9.1 V14.9 A3.6 3.6 0 0 1 14.9 18.5 H9.1 A3.6 3.6 0 0 1 5.5 14.9 V9.1 A3.6 3.6 0 0 1 9.1 5.5 Z",
            "",
            "",
            ""),
        [UiIcon.Warning] = new IconArt(
            "M9.74 7.95 A2.6 2.6 0 0 1 14.26 7.95 L18.58 15.51 A2.6 2.6 0 0 1 16.32 19.4 L7.68 19.4 A2.6 2.6 0 0 1 5.42 15.51 Z",
            "",
            "M12 9.6 L12 13.4",
            "M10.8 16.4 A1.2 1.2 0 1 0 13.2 16.4 A1.2 1.2 0 1 0 10.8 16.4 Z"),
        [UiIcon.Info] = new IconArt(
            "M3 12 A9 9 0 1 0 21 12 A9 9 0 1 0 3 12 Z",
            "",
            "M12 11 L12 16.4",
            "M10.7 7.9 A1.3 1.3 0 1 0 13.3 7.9 A1.3 1.3 0 1 0 10.7 7.9 Z"),
        [UiIcon.Checkmark] = new IconArt(
            "",
            "M5 12.6 L8.6 16.2 A1.6 1.6 0 0 0 10.93 16.13 L19 7",
            "",
            ""),
        [UiIcon.Dismiss] = new IconArt(
            "",
            "M6 6 L18 18 M18 6 L6 18",
            "",
            ""),
        [UiIcon.Settings] = new IconArt(
            "M6.3 7 A2.3 2.3 0 1 0 10.9 7 A2.3 2.3 0 1 0 6.3 7 Z M13.1 12 A2.3 2.3 0 1 0 17.7 12 A2.3 2.3 0 1 0 13.1 12 Z M7.3 17 A2.3 2.3 0 1 0 11.9 17 A2.3 2.3 0 1 0 7.3 17 Z",
            "M4 7 L6.3 7 M10.9 7 L20 7 M4 12 L13.1 12 M17.7 12 L20 12 M4 17 L7.3 17 M11.9 17 L20 17",
            "",
            ""),
        [UiIcon.Chart] = new IconArt(
            "",
            "M6 19 L6 13 M12 19 L12 5 M18 19 L18 9.5",
            "",
            ""),
        [UiIcon.Calendar] = new IconArt(
            "M7.6 5 H16.4 A3.6 3.6 0 0 1 20 8.6 V16.9 A3.6 3.6 0 0 1 16.4 20.5 H7.6 A3.6 3.6 0 0 1 4 16.9 V8.6 A3.6 3.6 0 0 1 7.6 5 Z",
            "M8.5 3 L8.5 6.6 M15.5 3 L15.5 6.6",
            "M4 10.4 L20 10.4",
            "M10.6 15.4 A1.4 1.4 0 1 0 13.4 15.4 A1.4 1.4 0 1 0 10.6 15.4 Z"),
        [UiIcon.Apps] = new IconArt(
            "M6 4 H8 A2 2 0 0 1 10 6 V8 A2 2 0 0 1 8 10 H6 A2 2 0 0 1 4 8 V6 A2 2 0 0 1 6 4 Z M16 4 H18 A2 2 0 0 1 20 6 V8 A2 2 0 0 1 18 10 H16 A2 2 0 0 1 14 8 V6 A2 2 0 0 1 16 4 Z M6 14 H8 A2 2 0 0 1 10 16 V18 A2 2 0 0 1 8 20 H6 A2 2 0 0 1 4 18 V16 A2 2 0 0 1 6 14 Z M16 14 H18 A2 2 0 0 1 20 16 V18 A2 2 0 0 1 18 20 H16 A2 2 0 0 1 14 18 V16 A2 2 0 0 1 16 14 Z",
            "",
            "",
            ""),
        [UiIcon.Globe] = new IconArt(
            "M3 12 A9 9 0 1 0 21 12 A9 9 0 1 0 3 12 Z",
            "",
            "M3 12 L21 12 M12 3 C8.4 7 8.4 17 12 21 C15.6 17 15.6 7 12 3",
            ""),
        [UiIcon.Plug] = new IconArt(
            "M9.2 8.5 H14.8 A3.2 3.2 0 0 1 18 11.7 V11.8 A3.2 3.2 0 0 1 14.8 15 H9.2 A3.2 3.2 0 0 1 6 11.8 V11.7 A3.2 3.2 0 0 1 9.2 8.5 Z",
            "M9.5 3.5 L9.5 8.5 M14.5 3.5 L14.5 8.5 M12 15 L12 20.5",
            "",
            ""),
        [UiIcon.Flame] = new IconArt(
            "M12.4 3.2 C13 7 18.2 9.5 18.2 14.8 A6.2 6.2 0 0 1 5.8 14.8 C5.8 12 7.2 10 8.8 8.6 C9 10 9.6 11 10.6 11 C11.4 8.6 10.8 5.6 12.4 3.2 Z",
            "",
            "",
            "M10.3 16 A1.7 1.7 0 1 0 13.7 16 A1.7 1.7 0 1 0 10.3 16 Z"),
        [UiIcon.Leaf] = new IconArt(
            "M19.5 4.5 C19.5 4.5 20 13 15.6 17.2 C12.6 20 7.4 19.8 5.9 18.5 C4.6 13 7.2 5.6 19.5 4.5 Z",
            "M4.2 19.8 L7.2 16.8",
            "M7.2 16.8 L12 12",
            ""),
        [UiIcon.Target] = new IconArt(
            "M3 12 A9 9 0 1 0 21 12 A9 9 0 1 0 3 12 Z",
            "",
            "M7.4 12 A4.6 4.6 0 1 0 16.6 12 A4.6 4.6 0 1 0 7.4 12 Z",
            "M10.8 12 A1.2 1.2 0 1 0 13.2 12 A1.2 1.2 0 1 0 10.8 12 Z"),
        [UiIcon.Star] = new IconArt(
            "M10.65 6.24 A1.52 1.52 0 0 1 13.35 6.24 L14.24 7.98 A2 2 0 0 0 15.7 9.04 L17.63 9.35 A1.52 1.52 0 0 1 18.47 11.92 L17.09 13.3 A2 2 0 0 0 16.53 15.02 L16.83 16.95 A1.52 1.52 0 0 1 14.65 18.54 L12.9 17.66 A2 2 0 0 0 11.1 17.66 L9.35 18.54 A1.52 1.52 0 0 1 7.17 16.95 L7.47 15.02 A2 2 0 0 0 6.91 13.3 L5.53 11.92 A1.52 1.52 0 0 1 6.37 9.35 L8.3 9.04 A2 2 0 0 0 9.76 7.98 Z",
            "",
            "",
            ""),
        [UiIcon.Heart] = new IconArt(
            "M12 20 C9 17.8 3.8 14 3.8 9.2 A4.5 4.5 0 0 1 12 7 A4.5 4.5 0 0 1 20.2 9.2 C20.2 14 15 17.8 12 20 Z",
            "",
            "",
            ""),
        [UiIcon.Book] = new IconArt(
            "M8.5 3.5 H15.5 A3 3 0 0 1 18.5 6.5 V17.5 A3 3 0 0 1 15.5 20.5 H8.5 A3 3 0 0 1 5.5 17.5 V6.5 A3 3 0 0 1 8.5 3.5 Z",
            "",
            "M9.8 4 L9.8 20",
            ""),
        [UiIcon.Code] = new IconArt(
            "",
            "M8.4 7.5 L4.85 10.83 A1.6 1.6 0 0 0 4.85 13.17 L8.4 16.5 M15.6 7.5 L19.15 10.83 A1.6 1.6 0 0 1 19.15 13.17 L15.6 16.5 M13.4 5 L10.6 19",
            "",
            ""),
        [UiIcon.Music] = new IconArt(
            "M4.9 17.6 A2.7 2.7 0 1 0 10.3 17.6 A2.7 2.7 0 1 0 4.9 17.6 Z M13.5 15.6 A2.7 2.7 0 1 0 18.9 15.6 A2.7 2.7 0 1 0 13.5 15.6 Z",
            "M10.3 17.6 V6.6 L18.9 4.8 V15.6",
            "",
            ""),
        [UiIcon.Game] = new IconArt(
            "M7.5 7.5 H16.5 A5 5 0 0 1 21.5 12.5 V12.5 A5 5 0 0 1 16.5 17.5 H7.5 A5 5 0 0 1 2.5 12.5 V12.5 A5 5 0 0 1 7.5 7.5 Z",
            "",
            "M7.5 10.6 L7.5 14.4 M5.6 12.5 L9.4 12.5",
            "M15.1 12.4 A1.5 1.5 0 1 0 18.1 12.4 A1.5 1.5 0 1 0 15.1 12.4 Z"),
        [UiIcon.Moon] = new IconArt(
            "M19.6 14.6 A8.6 8.6 0 0 1 9.4 4.4 A8.6 8.6 0 1 0 19.6 14.6 Z",
            "",
            "",
            "M16 6.6 A1.2 1.2 0 1 0 18.4 6.6 A1.2 1.2 0 1 0 16 6.6 Z"),
        [UiIcon.Sun] = new IconArt(
            "M7.6 12 A4.4 4.4 0 1 0 16.4 12 A4.4 4.4 0 1 0 7.6 12 Z",
            "M12 4.4 L12 2.4 M17.37 6.63 L18.79 5.21 M19.6 12 L21.6 12 M17.37 17.37 L18.79 18.79 M12 19.6 L12 21.6 M6.63 17.37 L5.21 18.79 M4.4 12 L2.4 12 M6.63 6.63 L5.21 5.21",
            "",
            ""),
        [UiIcon.Coffee] = new IconArt(
            "M5 9.5 H16 V14.5 A5 5 0 0 1 11 19.5 H10 A5 5 0 0 1 5 14.5 Z",
            "M16 10.8 H17.4 A2.6 2.6 0 0 1 17.4 16 H15.6 M8.5 3.4 L8.5 5.6 M12.5 3.4 L12.5 5.6",
            "",
            ""),
        [UiIcon.Folder] = new IconArt(
            "M4 8 A2.8 2.8 0 0 1 6.8 5.2 H9.8 A2 2 0 0 1 11.2 5.8 L12.6 7.2 H17.2 A2.8 2.8 0 0 1 20 10 V16.4 A2.8 2.8 0 0 1 17.2 19.2 H6.8 A2.8 2.8 0 0 1 4 16.4 Z",
            "",
            "",
            ""),
        [UiIcon.Trophy] = new IconArt(
            "M7.5 4.5 H16.5 V10 A4.5 4.5 0 0 1 7.5 10 Z",
            "M7.5 6.5 H4.5 V8 A3 3 0 0 0 7.8 11 M16.5 6.5 H19.5 V8 A3 3 0 0 1 16.2 11 M12 14.5 L12 18.2 M8.5 20 L15.5 20",
            "",
            ""),
        [UiIcon.Edit] = new IconArt(
            "M13.79 5.61 A2 2 0 0 1 16.61 5.61 L18.39 7.39 A2 2 0 0 1 18.39 10.21 L9.72 18.88 A2 2 0 0 1 8.47 19.46 L6.54 19.61 A2 2 0 0 1 4.39 17.46 L4.54 15.53 A2 2 0 0 1 5.12 14.28 Z",
            "",
            "",
            ""),
        [UiIcon.Copy] = new IconArt(
            "M12.2 9 H17.3 A3.2 3.2 0 0 1 20.5 12.2 V17.3 A3.2 3.2 0 0 1 17.3 20.5 H12.2 A3.2 3.2 0 0 1 9 17.3 V12.2 A3.2 3.2 0 0 1 12.2 9 Z",
            "M6.6 15.2 H6.5 A3 3 0 0 1 3.5 12.2 V6.5 A3 3 0 0 1 6.5 3.5 H12.2 A3 3 0 0 1 15.2 6.5 V6.6",
            "",
            ""),
        [UiIcon.Delete] = new IconArt(
            "M6.5 8.5 H17.5 L16.7 17.8 A2.7 2.7 0 0 1 14 20.3 H10 A2.7 2.7 0 0 1 7.3 17.8 Z",
            "M4.5 8.5 L19.5 8.5 M9.5 6 V5.5 A1.5 1.5 0 0 1 11 4 H13 A1.5 1.5 0 0 1 14.5 5.5 V6",
            "M10 12 L10 16.2 M14 12 L14 16.2",
            ""),
    }.ToFrozenDictionary();
}
