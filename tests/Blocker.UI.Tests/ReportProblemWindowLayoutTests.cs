using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;

namespace Blocker.UI.Tests;

public sealed class ReportProblemWindowLayoutTests
{
    [Fact]
    public async Task Description_text_has_the_same_inset_from_the_top_edge_as_from_the_left_edge()
    {
        (double left, double top) = await HeadlessUi.RunAsync(() =>
        {
            ReportProblemViewModel viewModel = new(new FakeIssueRelay(), new FakeFileDialogs(), new FakeWindowCapture(),
                new ReportEnvironment("1.7.0", "Windows 11"), new FakeDiagnosticLogs());
            ReportProblemWindow window = new(viewModel);
            window.Show();
            HeadlessUi.Layout(window);

            TextBox description = window.GetVisualDescendants().OfType<TextBox>()
                .Single(box => AutomationProperties.GetName(box) == "Description");
            TextPresenter presenter = description.GetVisualDescendants().OfType<TextPresenter>().Single();
            Point origin = presenter.TranslatePoint(default, description)!.Value;
            return (origin.X, origin.Y);
        });

        Assert.Equal(left, top);
    }
}
