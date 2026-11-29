using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace Blocker.Setup;

/// <summary>The single installer window: welcome, progress, and result.</summary>
internal sealed partial class MainWindow : Window
{
    private const string LogoFigures = "M 552.13 60.03 C 547.74 60.32, 543.72 61.96, 540.98 65.50 C 538.61 68.57, 537.68 72.47, 536.50 76.09 C 534.49 82.19, 532.50 88.30, 530.52 94.41 C 523.79 115.18, 517.17 135.99, 510.68 156.83 C 499.35 193.22, 488.39 229.71, 477.81 266.32 C 474.36 278.24, 470.95 290.18, 467.58 302.13 C 465.84 308.31, 464.03 314.48, 462.39 320.69 C 460.43 328.04, 459.52 336.30, 463.61 343.14 C 467.20 349.15, 473.79 352.39, 480.33 354.18 C 485.68 355.65, 491.20 356.63, 496.62 357.83 C 507.07 360.13, 517.52 362.47, 527.96 364.84 C 545.08 368.72, 562.14 372.83, 579.26 376.72 C 595.96 380.51, 612.71 384.09, 629.41 387.88 C 685.77 400.70, 741.93 414.40, 797.86 428.97 C 828.52 436.96, 859.11 445.21, 889.63 453.72 C 899.11 456.36, 908.59 459.03, 918.06 461.73 C 920.95 462.55, 923.83 463.37, 926.71 464.19 C 928.74 464.77, 930.83 465.52, 932.97 465.52 C 935.22 465.53, 937.21 464.88, 938.53 462.96 C 940.25 460.48, 940.00 457.08, 940.00 454.23 C 940.04 395.57, 940.00 336.92, 940.00 278.26 C 940.00 254.72, 940.00 231.17, 940.00 207.62 C 940.00 185.41, 940.18 162.94, 935.48 141.12 C 931.33 121.83, 923.02 103.32, 908.70 89.44 C 894.39 75.57, 875.63 67.80, 856.30 63.98 C 834.83 59.75, 812.81 60.00, 791.03 60.00 C 767.05 60.00, 743.08 60.00, 719.10 60.00 C 681.85 60.00, 644.60 60.00, 607.36 60.00 C 595.37 60.00, 583.38 60.00, 571.39 60.00 C 567.11 60.00, 562.83 60.00, 558.55 60.00 C 556.42 60.00, 554.25 59.89, 552.13 60.03 Z M 939.97 552.13 C 939.68 547.74, 938.04 543.72, 934.50 540.98 C 931.43 538.61, 927.53 537.68, 923.91 536.50 C 917.81 534.49, 911.70 532.50, 905.59 530.52 C 884.82 523.79, 864.01 517.17, 843.17 510.68 C 806.78 499.35, 770.29 488.39, 733.68 477.81 C 721.76 474.36, 709.82 470.95, 697.87 467.58 C 691.69 465.84, 685.52 464.03, 679.31 462.39 C 671.96 460.43, 663.70 459.52, 656.86 463.61 C 650.85 467.20, 647.61 473.79, 645.82 480.33 C 644.35 485.68, 643.37 491.20, 642.17 496.62 C 639.87 507.07, 637.53 517.52, 635.16 527.96 C 631.28 545.08, 627.17 562.14, 623.28 579.26 C 619.49 595.96, 615.91 612.71, 612.12 629.41 C 599.30 685.77, 585.60 741.93, 571.03 797.86 C 563.04 828.52, 554.79 859.11, 546.28 889.63 C 543.64 899.11, 540.97 908.59, 538.27 918.06 C 537.45 920.95, 536.63 923.83, 535.81 926.71 C 535.23 928.74, 534.48 930.83, 534.48 932.97 C 534.47 935.22, 535.12 937.21, 537.04 938.53 C 539.52 940.25, 542.92 940.00, 545.77 940.00 C 604.43 940.04, 663.08 940.00, 721.74 940.00 C 745.28 940.00, 768.83 940.00, 792.38 940.00 C 814.59 940.00, 837.06 940.18, 858.88 935.48 C 878.17 931.33, 896.68 923.02, 910.56 908.70 C 924.43 894.39, 932.20 875.63, 936.02 856.30 C 940.25 834.83, 940.00 812.81, 940.00 791.03 C 940.00 767.05, 940.00 743.08, 940.00 719.10 C 940.00 681.85, 940.00 644.60, 940.00 607.36 C 940.00 595.37, 940.00 583.38, 940.00 571.39 C 940.00 567.11, 940.00 562.83, 940.00 558.55 C 940.00 556.42, 940.11 554.25, 939.97 552.13 Z M 447.87 939.97 C 452.26 939.68, 456.28 938.04, 459.02 934.50 C 461.39 931.43, 462.32 927.53, 463.50 923.91 C 465.51 917.81, 467.50 911.70, 469.48 905.59 C 476.21 884.82, 482.83 864.01, 489.32 843.17 C 500.65 806.78, 511.61 770.29, 522.19 733.68 C 525.64 721.76, 529.05 709.82, 532.42 697.87 C 534.16 691.69, 535.97 685.52, 537.61 679.31 C 539.57 671.96, 540.48 663.70, 536.39 656.86 C 532.80 650.85, 526.21 647.61, 519.67 645.82 C 514.32 644.35, 508.80 643.37, 503.38 642.17 C 492.93 639.87, 482.48 637.53, 472.04 635.16 C 454.92 631.28, 437.86 627.17, 420.74 623.28 C 404.04 619.49, 387.29 615.91, 370.59 612.12 C 314.23 599.30, 258.07 585.60, 202.14 571.03 C 171.48 563.04, 140.89 554.79, 110.37 546.28 C 100.89 543.64, 91.41 540.97, 81.94 538.27 C 79.05 537.45, 76.17 536.63, 73.29 535.81 C 71.26 535.23, 69.17 534.48, 67.03 534.48 C 64.78 534.47, 62.79 535.12, 61.47 537.04 C 59.75 539.52, 60.00 542.92, 60.00 545.77 C 59.96 604.43, 60.00 663.08, 60.00 721.74 C 60.00 745.28, 60.00 768.83, 60.00 792.38 C 60.00 814.59, 59.82 837.06, 64.52 858.88 C 68.67 878.17, 76.98 896.68, 91.30 910.56 C 105.61 924.43, 124.37 932.20, 143.70 936.02 C 165.17 940.25, 187.19 940.00, 208.97 940.00 C 232.95 940.00, 256.92 940.00, 280.90 940.00 C 318.15 940.00, 355.40 940.00, 392.64 940.00 C 404.63 940.00, 416.62 940.00, 428.61 940.00 C 432.89 940.00, 437.17 940.00, 441.45 940.00 C 443.58 940.00, 445.75 940.11, 447.87 939.97 Z M 60.03 447.87 C 60.32 452.26, 61.96 456.28, 65.50 459.02 C 68.57 461.39, 72.47 462.32, 76.09 463.50 C 82.19 465.51, 88.30 467.50, 94.41 469.48 C 115.18 476.21, 135.99 482.83, 156.83 489.32 C 193.22 500.65, 229.71 511.61, 266.32 522.19 C 278.24 525.64, 290.18 529.05, 302.13 532.42 C 308.31 534.16, 314.48 535.97, 320.69 537.61 C 328.04 539.57, 336.30 540.48, 343.14 536.39 C 349.15 532.80, 352.39 526.21, 354.18 519.67 C 355.65 514.32, 356.63 508.80, 357.83 503.38 C 360.13 492.93, 362.47 482.48, 364.84 472.04 C 368.72 454.92, 372.83 437.86, 376.72 420.74 C 380.51 404.04, 384.09 387.29, 387.88 370.59 C 400.70 314.23, 414.40 258.07, 428.97 202.14 C 436.96 171.48, 445.21 140.89, 453.72 110.37 C 456.36 100.89, 459.03 91.41, 461.73 81.94 C 462.55 79.05, 463.37 76.17, 464.19 73.29 C 464.77 71.26, 465.52 69.17, 465.52 67.03 C 465.53 64.78, 464.88 62.79, 462.96 61.47 C 460.48 59.75, 457.08 60.00, 454.23 60.00 C 395.57 59.96, 336.92 60.00, 278.26 60.00 C 254.72 60.00, 231.17 60.00, 207.62 60.00 C 185.41 60.00, 162.94 59.82, 141.12 64.52 C 121.83 68.67, 103.32 76.98, 89.44 91.30 C 75.57 105.61, 67.80 124.37, 63.98 143.70 C 59.75 165.17, 60.00 187.19, 60.00 208.97 C 60.00 232.95, 60.00 256.92, 60.00 280.90 C 60.00 318.15, 60.00 355.40, 60.00 392.64 C 60.00 404.63, 60.00 416.62, 60.00 428.61 C 60.00 432.89, 60.00 437.17, 60.00 441.45 C 60.00 443.58, 59.89 445.75, 60.03 447.87 Z ";
    private readonly bool _uninstall;
    private readonly bool _updating;
    private bool _busy;
    private bool _finished;

    public MainWindow(bool uninstall)
    {
        InitializeComponent();
        _uninstall = uninstall;
        _updating = !uninstall && SetupEngine.IsInstalled;
        Geometry logo = Geometry.Parse(LogoFigures);
        logo.Freeze();
        Logo.Data = logo;
        Watermark.Data = logo;
        VersionText.Text = "v" + SetupEngine.Version;
        if (uninstall)
        {
            Title = "Uninstall Windows Detox";
            Heading.Text = "Remove Windows Detox?";
            Body.Text = "All protections are undone and both services are removed. This is refused while a detox session is running.";
            PrimaryButton.Content = "Uninstall";
        }
        else
        {
            Heading.Text = SetupEngine.IsInstalled ? "Update Windows Detox" : "Install Windows Detox";
            Body.Text = _updating
                ? "Replaces the program files and restarts the background services. Your settings, rules, plugin data and state are kept. This is refused while a detox session is running."
                : $"Installs to {SetupEngine.InstallDirectory}, registers the background services and starts the agent at sign-in. Nothing is changed on your system until you start a session.";
            PrimaryButton.Content = SetupEngine.IsInstalled ? "Update" : "Install";
        }
    }

    private async void OnPrimary(object sender, RoutedEventArgs e)
    {
        if (_finished)
        {
            Close();
            return;
        }

        _busy = true;
        PrimaryButton.IsEnabled = SecondaryButton.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        var engine = new SetupEngine(new Progress<string>(s => Status.Text = s));
        try
        {
            if (_uninstall)
            {
                bool pending = await engine.UninstallAsync(CancellationToken.None);
                Finish("Windows Detox was removed.", pending ? "A few files are in use and will be deleted when Windows restarts." : "Everything was removed.");
            }
            else
            {
                await engine.InstallAsync(CancellationToken.None);
                Finish(
                    _updating ? "Windows Detox is updated." : "Windows Detox is installed.",
                    "Open it from the Start menu. The background agent starts with it and at every sign-in.");
            }
        }
        catch (Exception ex) when (ex is SetupException or IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
        {
            Heading.Foreground = (Brush)FindResource("Danger");
            Finish(_uninstall ? "Uninstall failed." : _updating ? "Update failed." : "Installation failed.", ex.Message);
        }
    }

    private void Finish(string heading, string body)
    {
        _busy = false;
        _finished = true;
        Progress.Visibility = Visibility.Collapsed;
        Heading.Text = heading;
        Body.Text = body;
        Status.Text = string.Empty;
        PrimaryButton.Content = "Close";
        PrimaryButton.IsEnabled = true;
        SecondaryButton.Visibility = Visibility.Collapsed;
    }

    private void OnSecondary(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        // Interrupting a half-finished install would leave services registered without their files.
        e.Cancel = _busy;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Application.Current.Shutdown();
    }
}
