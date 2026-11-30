using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Blocker.Contracts;
using Blocker.UI.Controls;
using Blocker.UI.Controls.Services;
using Blocker.UI.Services;
using Blocker.UI.ViewModels;
using Blocker.UI.Views;
using Microsoft.Extensions.Time.Testing;
using Wpf.Ui.Controls;

namespace Blocker.UI.Tests;

[Trait("Category", "WindowsOnly")]
public sealed class NumberFieldFocusTests
{
    private static readonly Lock ApplicationGate = new();

    [Fact]
    public void Focused_number_fields_on_the_session_page_leave_room_for_their_digits()
    {
        List<string> cramped = RunOnStaThread(() =>
        {
            FakeServiceConnection connection = new();
            FakeSnackbarService snackbar = new();
            FakeDialogService dialogs = new();
            connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse([]));
            connection.On<AllowlistDto>(IpcMethods.AllowlistGet, () => new AllowlistDto([], []));
            AllowlistViewModel allowlist = new(connection, snackbar);
            SetupViewModel setup = new(connection, allowlist, dialogs, new FakeAppDialogs(), snackbar, new Navigator(), new FakeTicker(), new FakeTimeProvider());
            setup.SelectedDuration = setup.DurationOptions.Single(o => o.IsCustom);
            AppSetsViewModel sets = new(connection, snackbar, dialogs, allowlist);

            return CrampedFieldsWhenFocused(new SetupPage(setup, allowlist, sets), expectedFields: 4);
        });

        Assert.Empty(cramped);
    }

    [Theory]
    [InlineData(AppBudgetMode.Daily, 2)]
    [InlineData(AppBudgetMode.Weekly, 2)]
    [InlineData(AppBudgetMode.PerWeekday, 7)]
    public void Focused_number_fields_on_the_app_limits_page_leave_room_for_their_digits(AppBudgetMode mode, int expectedFields)
    {
        List<string> cramped = RunOnStaThread(() =>
        {
            FakeServiceConnection connection = new();
            InstalledAppDto notepad = new("Notepad", @"C:\n.exe", "nn", null, null, AppSourceDto.StartMenu);
            connection.On<ScanAppsResponse>(IpcMethods.AllowlistScanApps, () => new ScanAppsResponse([notepad]));
            connection.On<AppRulesDto>(IpcMethods.AppRulesGet, () => new AppRulesDto([]));
            connection.On<AppRulesStatusResponse>(IpcMethods.AppRulesStatus, () => new AppRulesStatusResponse([]));
            AppLimitsViewModel limits = new(connection, new FakeSnackbarService(), new FakeDialogService(), new FakeTimeProvider());
            limits.RefreshAsync(CancellationToken.None).GetAwaiter().GetResult();
            limits.SelectedItem = limits.Items.Single();
            limits.BudgetModeIndex = (int)mode;
            AppLimitsPage page = new(limits);
            (page.FindName("EditorTabs") as ListBox)!.SelectedIndex = 1;

            return CrampedFieldsWhenFocused(page, expectedFields);
        });

        Assert.Empty(cramped);
    }

    private static List<string> CrampedFieldsWhenFocused(Page page, int expectedFields)
    {
        Window window = new() { Width = 1400, Height = 1000, Content = page, ShowInTaskbar = false };
        window.Show();
        try
        {
            page.UpdateLayout();
            List<NumberBox> fields = Descendants<NumberBox>(page).Where(f => f.IsVisible).ToList();
            Assert.Equal(expectedFields, fields.Count);

            List<string> cramped = [];
            foreach (NumberBox field in fields)
            {
                field.Focus();
                Keyboard.Focus(field);
                page.UpdateLayout();
                FrameworkElement textHost = Descendants<FrameworkElement>(field).First(e => e.Name == "PART_ContentHost");
                double needed = DigitsWidth(field);
                if (textHost.ActualWidth < needed)
                {
                    cramped.Add(string.Create(CultureInfo.InvariantCulture, $"{AutomationName(field)}: text area {textHost.ActualWidth:F1}px of {field.ActualWidth:F1}px, needs {needed:F1}px"));
                }
            }

            return cramped;
        }
        finally
        {
            window.Close();
        }
    }

    private static string AutomationName(NumberBox field) =>
        System.Windows.Automation.AutomationProperties.GetName(field) is { Length: > 0 } name ? name : $"field of width {field.Width}";

    private static double DigitsWidth(NumberBox field)
    {
        string widest = new('8', field.Maximum.ToString("0", CultureInfo.InvariantCulture).Length);
        FormattedText text = new(
            widest,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(field.FontFamily, field.FontStyle, field.FontWeight, field.FontStretch),
            field.FontSize,
            Brushes.Black,
            VisualTreeHelper.GetDpi(field).PixelsPerDip);
        return text.WidthIncludingTrailingWhitespace;
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
            {
                yield return match;
            }

            foreach (T nested in Descendants<T>(child))
            {
                yield return nested;
            }
        }
    }

    private static void EnsureApplication()
    {
        lock (ApplicationGate)
        {
            if (Application.Current is not null)
            {
                return;
            }

            Application app = new() { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Blocker.UI.Controls;component/Themes/Blocker.xaml") });
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Blocker.UI;component/Resources/Shared.xaml") });
            Motion.Apply(app.Resources);
        }
    }

    private static T RunOnStaThread<T>(Func<T> work) => UiThread.Value.Invoke(() =>
    {
        EnsureApplication();
        return work();
    });

    private static readonly Lazy<Dispatcher> UiThread = new(StartUiThread);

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
