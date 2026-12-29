using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Blocker.UI.Sdk;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>The header row of a widget: what it shows on the left, its ring or month arrows on the right.</summary>
public static class WidgetHeader
{
    private const double RowHeight = 28;

    /// <summary>Gets the name a widget gives itself: the card's title or that of the stat or chart it starts with.</summary>
    /// <param name="node">The widget tree.</param>
    /// <returns>The name, or <see langword="null"/> when the host should use the plugin's.</returns>
    public static string? OwnTitle(UiNode node) => node is not UiCard card
        ? null
        : card.Title ?? card.Children.FirstOrDefault() switch
        {
            UiStatTile tile => tile.Label,
            UiBarChart chart => chart.Title,
            UiLineChart chart => chart.Title,
            UiDonutChart chart => chart.Title,
            UiHeatmap map => map.Title,
            _ => null,
        };

    internal static Grid Build(UiVisualBuilder owner, UiCard card, string hostTitle)
    {
        string name = OwnTitle(card) ?? hostTitle;
        var month = card.Children.FirstOrDefault() as UiMonthGrid;
        var title = Styled(
            new TextBlock { Text = month?.Title ?? name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap },
            "Blocker.Text.CardTitle");
        AutomationProperties.SetName(title, "Open " + name);
        var header = new Grid { Height = RowHeight, ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { title } };
        Control? accessory = card.Children.FirstOrDefault() switch
        {
            UiProgress progress when IsRing(progress) => owner.BuildRing(progress),
            UiMonthGrid { PreviousId: { } previous, NextId: { } next } => MonthGridVisuals.BuildMonthArrows(owner, previous, next),
            _ => null,
        };
        if (accessory is not null)
        {
            Grid.SetColumn(accessory, 1);
            accessory.VerticalAlignment = VerticalAlignment.Center;
            accessory.Margin = new Thickness(8, -8, 0, -8);
            header.Children.Add(accessory);
        }

        return header;
    }

    internal static IReadOnlyList<UiNode> Body(UiCard card) => card.Children.FirstOrDefault() switch
    {
        UiProgress progress when IsRing(progress) => [.. card.Children.Skip(1)],
        UiMonthGrid month => [month with { Title = null, PreviousId = null, NextId = null }, .. card.Children.Skip(1)],
        UiStatTile tile => [tile with { Label = string.Empty }, .. card.Children.Skip(1)],
        UiBarChart chart => [chart with { Title = null }, .. card.Children.Skip(1)],
        UiLineChart chart => [chart with { Title = null }, .. card.Children.Skip(1)],
        UiDonutChart chart => [chart with { Title = null }, .. card.Children.Skip(1)],
        UiHeatmap map => [map with { Title = null }, .. card.Children.Skip(1)],
        _ => card.Children,
    };

    private static bool IsRing(UiProgress progress) => string.IsNullOrEmpty(progress.Label);
}
