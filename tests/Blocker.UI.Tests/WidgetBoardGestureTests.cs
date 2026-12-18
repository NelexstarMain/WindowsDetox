using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blocker.Contracts;
using Blocker.UI.Controls.Services;
using Blocker.UI.Sdk;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.Time.Testing;

namespace Blocker.UI.Tests;

public sealed class WidgetBoardGestureTests
{
    private const double Gap = 16;
    private const double RowUnit = 38;

    private sealed class Rig(Window window, WidgetBoardViewModel board, WidgetGridPanel panel)
    {
        public Window Window { get; } = window;

        public WidgetBoardViewModel Board { get; } = board;

        public WidgetGridPanel Panel { get; } = panel;

        public double Cell => (Panel.Bounds.Width - (15 * Gap)) / 16;

        public Rect Cells(int column, int row, int cols, int rows) => new(
            column * (Cell + Gap),
            row * (RowUnit + Gap),
            (cols * Cell) + ((cols - 1) * Gap),
            (rows * RowUnit) + ((rows - 1) * Gap));

        public Rect Slot(int index) => Panel.SlotOf(Panel.Children[index]) ?? throw new InvalidOperationException("The widget was not laid out.");

        public Point InWindow(Point inPanel) => Panel.TranslatePoint(inPanel, Window)!.Value;

        public void Press(Point inPanel) => Window.MouseDown(InWindow(inPanel), MouseButton.Left);

        public void MoveTo(Point from, Point to)
        {
            for (int step = 1; step <= 8; step++)
            {
                Point point = new(from.X + ((to.X - from.X) * step / 8), from.Y + ((to.Y - from.Y) * step / 8));
                Window.MouseMove(InWindow(point), RawInputModifiers.LeftMouseButton);
            }

            Settle();
        }

        public void Release(Point inPanel)
        {
            Window.MouseUp(InWindow(inPanel), MouseButton.Left);
            Settle();
        }

        public void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }
    }

    private static Rig Show(int widgets)
    {
        Navigator navigator = new();
        WidgetBoardViewModel board = new(new InMemoryWidgetLayoutStore(), navigator);
        DashboardViewModel dashboard = new(new FakeServiceConnection(), new FakeDialogService(), new FakeAppDialogs(), new FakeSnackbarService(),
            navigator, new FakeTicker(), new FakeTimeProvider(), board);
        board.Update(Enumerable.Range(1, widgets).Select(i => Widget("plugin", i.ToString(System.Globalization.CultureInfo.InvariantCulture))));
        Window window = new() { Width = 1100, Height = 1400, Content = new DashboardPage(dashboard) };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        WidgetGridPanel panel = window.GetVisualDescendants().OfType<WidgetGridPanel>().First(p => p.Children.Count == widgets);
        board.IsEditing = true;
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        return new Rig(window, board, panel);
    }

    private static ContributionViewModel Widget(string plugin, string id)
    {
        UiContributionDto dto = new(plugin, id, plugin + id, UiJson.Serialize(Ui.Card(Ui.Text(id))), null);
        Assert.True(ContributionViewModel.TryCreate(dto, out ContributionViewModel? widget));
        return widget;
    }

    private static void AssertRect(Rect expected, Rect actual, string what)
    {
        Assert.True(
            Math.Abs(expected.X - actual.X) < 0.6 && Math.Abs(expected.Y - actual.Y) < 0.6 && Math.Abs(expected.Width - actual.Width) < 0.6 && Math.Abs(expected.Height - actual.Height) < 0.6,
            $"{what}: expected {expected} but it is {actual}");
    }

    [Fact]
    public async Task The_default_dashboard_has_two_widgets_side_by_side_on_the_sixteen_columns()
    {
        await HeadlessUi.RunAsync(() =>
        {
            Rig rig = Show(2);

            AssertRect(rig.Cells(0, 0, 8, 4), rig.Slot(0), "first widget");
            AssertRect(rig.Cells(8, 0, 8, 4), rig.Slot(1), "second widget");
        });
    }

    [Fact]
    public async Task A_dragged_widget_lands_exactly_on_the_cell_it_is_dropped_on()
    {
        await HeadlessUi.RunAsync(() =>
        {
            Rig rig = Show(2);
            Point grab = rig.Slot(0).TopLeft + new Vector(20, 20);
            Point drop = rig.Cells(4, 6, 8, 4).TopLeft + new Vector(20, 20);

            rig.Press(grab);
            rig.MoveTo(grab, drop);
            rig.Release(drop);

            AssertRect(rig.Cells(4, 6, 8, 4), rig.Slot(0), "dragged widget");
            AssertRect(rig.Cells(8, 0, 8, 4), rig.Slot(1), "widget that was not in the way");
        });
    }

    [Fact]
    public async Task A_widget_dropped_on_another_pushes_it_to_the_nearest_free_place_while_still_dragging()
    {
        await HeadlessUi.RunAsync(() =>
        {
            Rig rig = Show(2);
            Point grab = rig.Slot(0).TopLeft + new Vector(20, 20);
            Point over = rig.Cells(6, 0, 8, 4).TopLeft + new Vector(20, 20);

            rig.Press(grab);
            rig.MoveTo(grab, over);

            AssertRect(rig.Cells(8, 4, 8, 4), rig.Slot(1), "pushed widget while the drag is live");

            rig.Release(over);

            AssertRect(rig.Cells(6, 0, 8, 4), rig.Slot(0), "dragged widget");
            AssertRect(rig.Cells(8, 4, 8, 4), rig.Slot(1), "pushed widget");
        });
    }

    [Fact]
    public async Task Resizing_follows_the_pointer_smoothly_and_snaps_to_whole_cells_on_release()
    {
        await HeadlessUi.RunAsync(() =>
        {
            Rig rig = Show(2);
            Control widget = rig.Panel.Children[0];
            Rect start = rig.Slot(0);
            Point handle = start.BottomRight - new Vector(15, 15);
            Vector pull = new(2.4 * (rig.Cell + Gap), 1.4 * (RowUnit + Gap));

            rig.Press(handle);
            rig.MoveTo(handle, handle + pull);

            Rect followed = new(start.X, start.Y, start.Width + pull.X, start.Height + pull.Y);
            Rect rounded = new(Math.Round(followed.X), Math.Round(followed.Y), Math.Ceiling(followed.Width), Math.Ceiling(followed.Height));
            Assert.True(rounded == widget.Bounds, $"widget while the pointer is down: expected {rounded} but it is {widget.Bounds}");

            rig.Release(handle + pull);

            AssertRect(rig.Cells(0, 0, 10, 5), rig.Slot(0), "resized widget");
            AssertRect(rig.Cells(8, 5, 8, 4), rig.Slot(1), "widget that was in the way");
        });
    }
}
