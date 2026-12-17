using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Templates;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.UI.Controls;
using Blocker.UI.Controls.Services;
using Blocker.UI.Services;
using Microsoft.Extensions.Time.Testing;
using Blocker.UI.Sdk;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Path = Avalonia.Controls.Shapes.Path;

namespace Blocker.UI.Tests;

public sealed class WidgetFaceIconCentringTests
{
    private const string ForestIcon = "M40.7 23.73 A11 11 0 0 1 59.3 23.73 L75.34 49.13 A11 11 0 0 1 66.04 66 L33.96 66 A11 11 0 0 1 24.66 49.13 Z M50 76 H50 A5 5 0 0 1 55 81 V86 A5 5 0 0 1 50 91 H50 A5 5 0 0 1 45 86 V81 A5 5 0 0 1 50 76 Z";
    private const string GoalsIcon = "M22 16 A4.5 4.5 0 0 1 31 16 V18 H76 Q86 18 81 27 L74 38 L81 49 Q86 58 76 58 H31 V85.5 A4.5 4.5 0 0 1 22 85.5 Z";

    [Theory]
    [InlineData("com.windowsdetox.focusforest", ForestIcon)]
    [InlineData("com.windowsdetox.goals", GoalsIcon)]
    public async Task Widget_header_icon_is_centred_in_its_badge(string pluginId, string iconData)
    {
        Point glyphCentre = default;
        Point badgeCentre = default;
        await HeadlessUi.RunAsync(() =>
        {
            UiContributionDto dto = new(pluginId, "widget", "Widget", UiJson.Serialize(Ui.Card(Ui.Text("x"))), iconData);
            Assert.True(ContributionViewModel.TryCreate(dto, out ContributionViewModel? widget));
            Navigator navigator = new();
            DashboardViewModel dashboard = new(new FakeServiceConnection(), new FakeDialogService(), new FakeAppDialogs(), new FakeSnackbarService(),
                navigator, new FakeTicker(), new FakeTimeProvider(), new WidgetBoardViewModel(new InMemoryWidgetLayoutStore(), navigator));
            DashboardPage page = new(dashboard);
            DataTemplate face = Assert.IsType<DataTemplate>(page.Resources["App.WidgetFace"]);
            ContentControl host = new() { Content = widget, ContentTemplate = face };
            HeadlessUi.Layout(host);

            ShapeBadge badge = host.GetVisualDescendants().OfType<ShapeBadge>().First();
            Path path = badge.GetVisualDescendants().OfType<Path>().First(p => p.IsVisible);
            Rect rendered = (path.RenderedGeometry ?? throw new InvalidOperationException("Icon was not laid out.")).Bounds;
            glyphCentre = path.TranslatePoint(rendered.Center, badge)!.Value;
            badgeCentre = new Point(badge.Bounds.Width / 2, badge.Bounds.Height / 2);
        });

        Assert.Equal(badgeCentre.X, glyphCentre.X, 0.5);
        Assert.Equal(badgeCentre.Y, glyphCentre.Y, 0.5);
    }
}
