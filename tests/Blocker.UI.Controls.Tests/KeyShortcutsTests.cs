using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Blocker.UI.Controls.Rendering;
using Blocker.UI.Sdk;

namespace Blocker.UI.Controls.Tests;

public sealed class KeyShortcutsTests
{
    [Fact]
    public Task Delete_in_a_row_clicks_the_rows_delete_button() =>
        HeadlessUi.RunAsync(() =>
        {
            (Button edit, Button delete, Func<int> clicks) = Row();
            var row = new StackPanel { Children = { edit, delete } };
            KeyShortcuts.SetIsScope(row, true);

            Assert.True(KeyShortcuts.TryDelete(edit));
            Assert.Equal(1, clicks());
        });

    [Fact]
    public Task Delete_in_an_item_of_a_list_clicks_that_items_delete_button() =>
        HeadlessUi.RunAsync(() =>
        {
            (Button edit, Button delete, Func<int> clicks) = Row();
            (Button otherEdit, Button otherDelete, Func<int> otherClicks) = Row();
            var list = new ItemsControl();
            list.Items.Add(new StackPanel { Children = { edit, delete } });
            list.Items.Add(new StackPanel { Children = { otherEdit, otherDelete } });
            HeadlessUi.Layout(list);

            Assert.True(KeyShortcuts.TryDelete(otherEdit));
            Assert.Equal(0, clicks());
            Assert.Equal(1, otherClicks());
        });

    [Fact]
    public Task Delete_on_the_delete_button_itself_clicks_it() =>
        HeadlessUi.RunAsync(() =>
        {
            (_, Button delete, Func<int> clicks) = Row();

            Assert.True(KeyShortcuts.TryDelete(delete));
            Assert.Equal(1, clicks());
        });

    [Fact]
    public async Task Delete_on_a_spinner_button_outside_any_row_returns_instead_of_hanging()
    {
        Task<bool> delete = HeadlessUi.RunAsync(() =>
        {
            var spinner = new NumericUpDown();
            var window = new Window { Width = 400, Height = 300, Content = spinner };
            window.Show();
            HeadlessUi.Layout(spinner);
            Button spinnerButton = spinner.GetVisualDescendants().OfType<RepeatButton>().First();

            return KeyShortcuts.TryDelete(spinnerButton);
        });

        Exception? hang = await Record.ExceptionAsync(() => delete.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));

        Assert.True(hang is null, "TryDelete did not return within 10 seconds (hang)");
        Assert.False(await delete);
    }

    [Fact]
    public Task Delete_outside_any_row_deletes_nothing() =>
        HeadlessUi.RunAsync(() =>
        {
            (Button edit, Button delete, Func<int> clicks) = Row();
            _ = new StackPanel { Children = { edit, delete } };

            Assert.False(KeyShortcuts.TryDelete(edit));
            Assert.Equal(0, clicks());
        });

    [Fact]
    public Task Delete_in_a_row_with_two_delete_buttons_deletes_nothing() =>
        HeadlessUi.RunAsync(() =>
        {
            (Button edit, Button delete, Func<int> clicks) = Row();
            (_, Button second, Func<int> secondClicks) = Row();
            var row = new StackPanel { Children = { edit, delete, second } };
            KeyShortcuts.SetIsScope(row, true);

            Assert.False(KeyShortcuts.TryDelete(edit));
            Assert.Equal(0, clicks() + secondClicks());
        });

    [Fact]
    public Task Delete_in_a_text_box_stays_with_the_text() =>
        HeadlessUi.RunAsync(() =>
        {
            (_, Button delete, Func<int> clicks) = Row();
            var box = new TextBox();
            var row = new StackPanel { Children = { box, delete } };
            KeyShortcuts.SetIsScope(row, true);

            Assert.False(KeyShortcuts.TryDelete(box));
            Assert.Equal(0, clicks());
        });

    [Fact]
    public Task Delete_in_a_disabled_delete_button_row_deletes_nothing() =>
        HeadlessUi.RunAsync(() =>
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
    public async Task Delete_in_a_plugin_row_clicks_its_remove_button(string label, UiIcon? icon)
    {
        List<UiAction> actions = await HeadlessUi.RunAsync(() =>
        {
            List<UiAction> raised = [];
            UiNodeView view = new();
            view.ActionInvoked += (_, action) => raised.Add(action);
            view.Node = Ui.Page("Goals", [Ui.Row(new UiButton("done", "Done"), new UiButton("remove", label, UiButtonVariant.Subtle, icon) { IconOnly = icon is not null })]);
            HeadlessUi.Layout(view);

            Assert.True(KeyShortcuts.TryDelete(Find(view, "done")));
            return raised;
        });

        Assert.Equal("remove", Assert.Single(actions).ElementId);
    }

    [Fact]
    public async Task Delete_beside_an_ordinary_plugin_button_deletes_nothing()
    {
        List<UiAction> actions = await HeadlessUi.RunAsync(() =>
        {
            List<UiAction> raised = [];
            UiNodeView view = new();
            view.ActionInvoked += (_, action) => raised.Add(action);
            view.Node = Ui.Page("Goals", [Ui.Row(new UiButton("done", "Done"), new UiButton("open", "Open"))]);
            HeadlessUi.Layout(view);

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

    private static Button Find(Visual root, string automationId) =>
        root.GetVisualDescendants().OfType<Button>().First(b => AutomationProperties.GetAutomationId(b) == automationId);
}
