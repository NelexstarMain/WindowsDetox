using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

[Trait("Category", "WindowsOnly")]
public sealed class KeyShortcutsTests
{
    private static readonly Lazy<Dispatcher> UiThread = new(StartUiThread);

    [Fact]
    public void Delete_in_a_row_clicks_the_rows_delete_button() =>
        UiThread.Value.Invoke(() =>
        {
            (Button edit, Button delete, Func<int> clicks) = Row();
            var row = new StackPanel { Children = { edit, delete } };
            KeyShortcuts.SetIsScope(row, true);

            Assert.True(KeyShortcuts.TryDelete(edit));
            Assert.Equal(1, clicks());
        });

    [Fact]
    public void Delete_in_an_item_of_a_list_clicks_that_items_delete_button() =>
        UiThread.Value.Invoke(() =>
        {
            (Button edit, Button delete, Func<int> clicks) = Row();
            (Button otherEdit, Button otherDelete, Func<int> otherClicks) = Row();
            var list = new ItemsControl();
            list.Items.Add(new StackPanel { Children = { edit, delete } });
            list.Items.Add(new StackPanel { Children = { otherEdit, otherDelete } });
            Layout(list);

            Assert.True(KeyShortcuts.TryDelete(otherEdit));
            Assert.Equal(0, clicks());
            Assert.Equal(1, otherClicks());
        });

    [Fact]
    public void Delete_on_the_delete_button_itself_clicks_it() =>
        UiThread.Value.Invoke(() =>
        {
            (_, Button delete, Func<int> clicks) = Row();

            Assert.True(KeyShortcuts.TryDelete(delete));
            Assert.Equal(1, clicks());
        });

    [Fact]
    public void Delete_outside_any_row_deletes_nothing() =>
        UiThread.Value.Invoke(() =>
        {
            (Button edit, Button delete, Func<int> clicks) = Row();
            _ = new StackPanel { Children = { edit, delete } };

            Assert.False(KeyShortcuts.TryDelete(edit));
            Assert.Equal(0, clicks());
        });

    [Fact]
    public void Delete_in_a_row_with_two_delete_buttons_deletes_nothing() =>
        UiThread.Value.Invoke(() =>
        {
            (Button edit, Button delete, Func<int> clicks) = Row();
            (_, Button second, Func<int> secondClicks) = Row();
            var row = new StackPanel { Children = { edit, delete, second } };
            KeyShortcuts.SetIsScope(row, true);

            Assert.False(KeyShortcuts.TryDelete(edit));
            Assert.Equal(0, clicks() + secondClicks());
        });

    [Fact]
    public void Delete_in_a_text_box_stays_with_the_text() =>
        UiThread.Value.Invoke(() =>
        {
            (_, Button delete, Func<int> clicks) = Row();
            var box = new TextBox();
            var row = new StackPanel { Children = { box, delete } };
            KeyShortcuts.SetIsScope(row, true);

            Assert.False(KeyShortcuts.TryDelete(box));
            Assert.Equal(0, clicks());
        });

    [Fact]
    public void Delete_in_a_disabled_delete_button_row_deletes_nothing() =>
        UiThread.Value.Invoke(() =>
        {
            (Button edit, Button delete, Func<int> clicks) = Row();
            delete.IsEnabled = false;
            var row = new StackPanel { Children = { edit, delete } };
            KeyShortcuts.SetIsScope(row, true);

            Assert.False(KeyShortcuts.TryDelete(edit));
            Assert.Equal(0, clicks());
        });

    [Theory]
    [InlineData("Remove", null)]
    [InlineData("Delete", null)]
    [InlineData("Clear", UiIcon.Delete)]
    public void Delete_in_a_plugin_row_clicks_its_remove_button(string label, UiIcon? icon)
    {
        List<UiAction> actions = UiThread.Value.Invoke(() =>
        {
            List<UiAction> raised = [];
            UiNodeView view = new();
            view.ActionInvoked += (_, action) => raised.Add(action);
            view.Node = Ui.Page("Goals", [Ui.Row(new UiButton("done", "Done"), new UiButton("remove", label, UiButtonVariant.Subtle, icon) { IconOnly = icon is not null })]);
            Layout(view);

            Assert.True(KeyShortcuts.TryDelete(Find(view, "done")));
            return raised;
        });

        Assert.Equal("remove", Assert.Single(actions).ElementId);
    }

    [Fact]
    public void Delete_beside_an_ordinary_plugin_button_deletes_nothing()
    {
        List<UiAction> actions = UiThread.Value.Invoke(() =>
        {
            List<UiAction> raised = [];
            UiNodeView view = new();
            view.ActionInvoked += (_, action) => raised.Add(action);
            view.Node = Ui.Page("Goals", [Ui.Row(new UiButton("done", "Done"), new UiButton("open", "Open"))]);
            Layout(view);

            Assert.False(KeyShortcuts.TryDelete(Find(view, "done")));
            return raised;
        });

        Assert.Empty(actions);
    }

    private static (Button Edit, Button Delete, Func<int> Clicks) Row()
    {
        int clicks = 0;
        var edit = new Button { Content = "Edit" };
        var delete = new Button { Content = "Remove" };
        KeyShortcuts.SetIsDeleteButton(delete, true);
        delete.Click += (_, _) => clicks++;
        return (edit, delete, () => clicks);
    }

    private static Button Find(DependencyObject root, string automationId) =>
        Descendants(root).OfType<Button>().First(b => AutomationProperties.GetAutomationId(b) == automationId);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (DependencyObject nested in Descendants(child))
            {
                yield return nested;
            }
        }
    }

    private static void Layout(UIElement view)
    {
        view.Measure(new Size(600, 400));
        view.Arrange(new Rect(0, 0, 600, 400));
        view.UpdateLayout();
    }

    private static Dispatcher StartUiThread()
    {
        Dispatcher? dispatcher = null;
        using ManualResetEventSlim ready = new();
        Thread thread = new(() =>
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        })
        {
            IsBackground = true,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        return dispatcher!;
    }
}
