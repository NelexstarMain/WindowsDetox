using Avalonia.Controls;
using Avalonia.Threading;
using Blocker.UI.Render.Explore;
using Blocker.UI.ViewModels;

namespace Blocker.UI.Tests;

public sealed class ExploreSelfTests
{
    [Fact]
    public void Generated_domains_and_wildcards_are_accepted_by_the_domain_validator()
    {
        ExploreText text = new(new Random(3));

        for (int i = 0; i < 40; i++)
        {
            Assert.True(DomainPatternValidator.Validate(text.Create(TextKind.Domain, TextHint.Domain)).IsValid);
            Assert.True(DomainPatternValidator.Validate(text.Create(TextKind.Wildcard, TextHint.Domain)).IsValid);
        }
    }

    [Fact]
    public void The_duplicate_rule_repeats_the_last_domain()
    {
        ExploreText text = new(new Random(5));
        string last = text.Create(TextKind.Domain, TextHint.Domain);

        Assert.Equal(last, text.Create(TextKind.Duplicate, TextHint.Domain));
    }

    [Fact]
    public void Long_text_has_the_promised_length_for_every_hint()
    {
        ExploreText text = new(new Random(5));

        Assert.Equal(ExploreText.LongLength, text.Create(TextKind.Long, TextHint.Domain).Length);
        Assert.Equal(ExploreText.LongLength, text.Create(TextKind.Long, TextHint.Any).Length);
    }

    [Fact]
    public void The_same_seed_generates_the_same_texts()
    {
        string[] first = Texts(new ExploreText(new Random(9)));
        string[] second = Texts(new ExploreText(new Random(9)));

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task Overlapping_buttons_are_reported_and_separate_ones_are_not()
    {
        (int overlapping, int separate) = await HeadlessUi.RunAsync(() => (CountOverlaps(offset: 20), CountOverlaps(offset: 200)));

        Assert.Equal(1, overlapping);
        Assert.Equal(0, separate);
    }

    [Fact]
    public async Task A_button_sticking_out_of_the_window_is_reported()
    {
        int outside = await HeadlessUi.RunAsync(() =>
        {
            Canvas canvas = new();
            Button button = new() { Content = "Far away", Width = 100, Height = 32 };
            Canvas.SetLeft(button, 380);
            Canvas.SetTop(button, 10);
            canvas.Children.Add(button);
            Window window = new() { Width = 400, Height = 300, Content = canvas };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            return ExploreAudit.Run(window, "test").Count(f => f.Kind == "outside-window");
        });

        Assert.Equal(1, outside);
    }

    [Fact]
    public async Task An_exception_nobody_handled_is_recorded_by_the_trap()
    {
        IReadOnlyList<string> errors = await HeadlessUi.RunAsync(() =>
        {
            using ExploreTrap trap = new();
            Dispatcher.UIThread.Post(() => throw new InvalidOperationException("boom"));
            Dispatcher.UIThread.RunJobs();
            ExploreSession.FlushUnobserved();
            return (IReadOnlyList<string>)trap.Errors.ToArray();
        });

        Assert.Contains(errors, e => e.Contains("boom", StringComparison.Ordinal));
    }

    private static string[] Texts(ExploreText text) => [.. Enumerable.Range(0, 30).Select(_ => text.Next(TextHint.Any).Text)];

    private static int CountOverlaps(double offset)
    {
        Canvas canvas = new();
        Button first = new() { Content = "First", Width = 100, Height = 32 };
        Button second = new() { Content = "Second", Width = 100, Height = 32 };
        Canvas.SetLeft(first, 10);
        Canvas.SetTop(first, 10);
        Canvas.SetLeft(second, 10 + offset);
        Canvas.SetTop(second, 10);
        canvas.Children.Add(first);
        canvas.Children.Add(second);
        Window window = new() { Width = 400, Height = 300, Content = canvas };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return ExploreAudit.Run(window, "test").Count(f => f.Kind == "overlap");
    }
}
