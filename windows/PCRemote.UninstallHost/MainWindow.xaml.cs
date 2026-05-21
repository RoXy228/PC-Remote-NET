using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PCRemote.UninstallHost;

public partial class MainWindow : Window
{
    private enum UninstallPage
    {
        Confirm,
        Removing,
        Finish
    }

    private static readonly TimeSpan MinimumRemovingDuration = TimeSpan.FromSeconds(2.2);

    private readonly LaunchOptions _options;
    private readonly DispatcherTimer _progressTimer;
    private UninstallPage _currentPage = UninstallPage.Confirm;
    private double _progressValue;
    private double _progressTarget;
    private bool _uninstallSucceeded;
    private string? _uninstallError;
    private string? _uninstallLogPath;
    private DateTime _removingShownUtc;

    public MainWindow(LaunchOptions options)
    {
        _options = options;
        InitializeComponent();

        _progressTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(220)
        };
        _progressTimer.Tick += ProgressTimer_Tick;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        ApplyLocalization();
        SwitchPage(UninstallPage.Confirm);
    }

    private void ApplyLocalization()
    {
        Title = UninstallLocalization.Get("WindowTitle");
        ShellTitleText.Text = UninstallLocalization.Get("ShellTitle");
        ProductTitleText.Text = UninstallLocalization.Get("ProductTitle");
        ProductIntroText.Text = UninstallLocalization.Get("ProductIntro");
        KeyPointsTitleText.Text = UninstallLocalization.Get("KeyPointsTitle");
        KeyPoint1Text.Text = UninstallLocalization.Get("KeyPoint1");
        KeyPoint2Text.Text = UninstallLocalization.Get("KeyPoint2");
        KeyPoint3Text.Text = UninstallLocalization.Get("KeyPoint3");
        ConfirmQuestionText.Text = UninstallLocalization.Get("ConfirmTitle");
        ConfirmBodyText.Text = UninstallLocalization.Get("ConfirmBody");
        RemovingQuestionText.Text = UninstallLocalization.Get("RemovingQuestion");
        RemovingStatusText.Text = UninstallLocalization.Get("RemovingStart");
        RemovingPhaseText.Text = UninstallLocalization.Get("RemovingStart");
        CancelButton.Content = UninstallLocalization.Get("Cancel");
        ActionButton.Content = UninstallLocalization.Get("Uninstall");
    }

    private void SwitchPage(UninstallPage page)
    {
        _currentPage = page;
        ConfirmPage.Visibility = page == UninstallPage.Confirm ? Visibility.Visible : Visibility.Collapsed;
        RemovingPage.Visibility = page == UninstallPage.Removing ? Visibility.Visible : Visibility.Collapsed;
        FinishPage.Visibility = page == UninstallPage.Finish ? Visibility.Visible : Visibility.Collapsed;

        switch (page)
        {
            case UninstallPage.Confirm:
                PageTitleText.Text = UninstallLocalization.Get("ConfirmTitle");
                PageSubtitleText.Text = UninstallLocalization.Get("ConfirmSubtitle");
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.IsEnabled = true;
                ActionButton.IsEnabled = true;
                ActionButton.Content = UninstallLocalization.Get("Uninstall");
                break;
            case UninstallPage.Removing:
                PageTitleText.Text = UninstallLocalization.Get("RemovingTitle");
                PageSubtitleText.Text = UninstallLocalization.Get("RemovingSubtitle");
                CancelButton.Visibility = Visibility.Collapsed;
                ActionButton.IsEnabled = false;
                ActionButton.Content = UninstallLocalization.Get("Uninstall");
                break;
            case UninstallPage.Finish:
                PageTitleText.Text = _uninstallSucceeded
                    ? UninstallLocalization.Get("FinishSuccessTitle")
                    : UninstallLocalization.Get("FinishFailTitle");
                PageSubtitleText.Text = _uninstallSucceeded
                    ? UninstallLocalization.Get("RemovingDone")
                    : UninstallLocalization.Get("FinishFailBody");
                CancelButton.Visibility = Visibility.Collapsed;
                ActionButton.IsEnabled = true;
                ActionButton.Content = UninstallLocalization.Get("Close");
                break;
        }
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage == UninstallPage.Removing)
        {
            return;
        }

        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private async void Action_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage == UninstallPage.Finish)
        {
            Close();
            return;
        }

        await StartUninstallAsync();
    }

    private async Task StartUninstallAsync()
    {
        _uninstallSucceeded = false;
        _uninstallError = null;
        _uninstallLogPath = Path.Combine(
            Path.GetTempPath(),
            "PCRemoteUninstall-" + Guid.NewGuid().ToString("N") + ".log");

        _progressValue = 0;
        _progressTarget = 10;
        SetProgress(6);
        RemovingStatusText.Text = UninstallLocalization.Get("RemovingStart");
        RemovingPhaseText.Text = UninstallLocalization.Get("RemovingStart");

        SwitchPage(UninstallPage.Removing);
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);

        _removingShownUtc = DateTime.UtcNow;
        _progressTimer.Start();

        try
        {
            await RunUninstallerAsync();
            await EnsureMinimumRemovingDurationAsync();
            await FinishProgressAsync();
            _progressTimer.Stop();
            _uninstallSucceeded = true;
            RemovingStatusText.Text = UninstallLocalization.Get("RemovingDone");
            RemovingPhaseText.Text = UninstallLocalization.Get("RemovingDone");
        }
        catch (Exception ex)
        {
            _progressTimer.Stop();
            _uninstallSucceeded = false;
            _uninstallError = ex.Message;
        }

        PrepareFinishState();
        SwitchPage(UninstallPage.Finish);
    }

    private async Task RunUninstallerAsync()
    {
        var uninstallerPath = UninstallRunner.FindUninstaller(_options.InstallDirectory);
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = uninstallerPath,
            Arguments = UninstallRunner.BuildArguments(new[]
            {
                "/LOG=" + QuoteArgument(_uninstallLogPath ?? string.Empty)
            }),
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = _options.InstallDirectory
        });

        if (process is null)
        {
            throw new InvalidOperationException(UninstallLocalization.Get("UninstallerStartFailed"));
        }

        EnsureProgressTarget(24);

        while (!process.HasExited)
        {
            await Task.Delay(350);
            Dispatcher.Invoke(UpdateStatusFromLog);
        }

        await WaitForProcessExitAsync(process);

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(UninstallLocalization.Format("UninstallerExitCode", process.ExitCode));
        }
    }

    private void UpdateStatusFromLog()
    {
        AdvanceFallbackProgress();

        if (string.IsNullOrWhiteSpace(_uninstallLogPath) || !File.Exists(_uninstallLogPath))
        {
            return;
        }

        try
        {
            var line = File.ReadLines(_uninstallLogPath)
                .Reverse()
                .FirstOrDefault(static value => !string.IsNullOrWhiteSpace(value));

            if (line is null)
            {
                return;
            }

            if (line.IndexOf("Deleting uninstall information", StringComparison.OrdinalIgnoreCase) >= 0 ||
                line.IndexOf("Removing uninstaller", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                RemovingStatusText.Text = UninstallLocalization.Get("RemovingCleanup");
                RemovingPhaseText.Text = UninstallLocalization.Get("RemovingCleanup");
                EnsureProgressTarget(90);
            }
            else if (line.IndexOf("Delete file", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     line.IndexOf("Delete directory", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     line.IndexOf("Uninstalling", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                RemovingStatusText.Text = UninstallLocalization.Get("RemovingFiles");
                RemovingPhaseText.Text = UninstallLocalization.Get("RemovingFiles");
                EnsureProgressTarget(72);
            }
            else if (line.IndexOf("Need to restart", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     line.IndexOf("Stopping", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     line.IndexOf("Run entry", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                RemovingStatusText.Text = UninstallLocalization.Get("RemovingStopApp");
                RemovingPhaseText.Text = UninstallLocalization.Get("RemovingStopApp");
                EnsureProgressTarget(42);
            }
        }
        catch
        {
            // The log can be locked while the uninstaller is writing to it.
        }
    }

    private void PrepareFinishState()
    {
        if (_uninstallSucceeded)
        {
            FinishBadge.Background = FindBrush("SuccessBrush");
            FinishBadgeText.Text = "✓";
            FinishTitleText.Text = UninstallLocalization.Get("FinishSuccessTitle");
            FinishBodyText.Text = UninstallLocalization.Get("FinishSuccessBody");
            return;
        }

        FinishBadge.Background = FindBrush("DangerBrush");
        FinishBadgeText.Text = "!";
        FinishTitleText.Text = UninstallLocalization.Get("FinishFailTitle");
        FinishBodyText.Text = string.IsNullOrWhiteSpace(_uninstallError)
            ? UninstallLocalization.Get("FinishFailBody")
            : $"{UninstallLocalization.Get("FinishFailBody")}{Environment.NewLine}{Environment.NewLine}{_uninstallError}";
    }

    private void ProgressTimer_Tick(object? sender, EventArgs e)
    {
        AdvanceFallbackProgress();

        if (_progressValue >= _progressTarget)
        {
            return;
        }

        _progressValue += _progressValue < 40 ? 3 : 1.5;
        if (_progressValue > _progressTarget)
        {
            _progressValue = _progressTarget;
        }

        UpdateProgressVisual();
    }

    private void AdvanceFallbackProgress()
    {
        if (_currentPage != UninstallPage.Removing || _removingShownUtc == default)
        {
            return;
        }

        var elapsed = DateTime.UtcNow - _removingShownUtc;
        if (elapsed >= TimeSpan.FromMilliseconds(650))
        {
            EnsureProgressTarget(34);
        }

        if (elapsed >= TimeSpan.FromMilliseconds(1300))
        {
            EnsureProgressTarget(56);
        }

        if (elapsed >= TimeSpan.FromMilliseconds(2000))
        {
            EnsureProgressTarget(76);
        }
    }

    private void ProgressTrack_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateProgressVisual();
    }

    private void SetProgress(double value)
    {
        _progressValue = Math.Max(0, Math.Min(100, value));
        if (_progressTarget < _progressValue)
        {
            _progressTarget = _progressValue;
        }

        UpdateProgressVisual();
    }

    private void EnsureProgressTarget(double value)
    {
        _progressTarget = Math.Max(_progressTarget, Math.Min(100, value));
    }

    private void UpdateProgressVisual()
    {
        var percent = Math.Max(0, Math.Min(100, _progressValue));
        RemovingPercentText.Text = $"{Math.Round(percent)}%";
        if (ProgressTrack.ActualWidth <= 0)
        {
            return;
        }

        ProgressFill.Width = ProgressTrack.ActualWidth * (percent / 100d);
    }

    private async Task EnsureMinimumRemovingDurationAsync()
    {
        var remaining = MinimumRemovingDuration - (DateTime.UtcNow - _removingShownUtc);
        if (remaining > TimeSpan.Zero)
        {
            await Task.Delay(remaining);
        }
    }

    private async Task FinishProgressAsync()
    {
        EnsureProgressTarget(100);

        while (_progressValue < 100)
        {
            await Task.Delay(35);
            if (_progressValue < _progressTarget)
            {
                _progressValue = Math.Min(100, _progressValue + 4);
                UpdateProgressVisual();
            }
        }
    }

    private SolidColorBrush FindBrush(string key)
    {
        return (SolidColorBrush)FindResource(key);
    }

    private static Task WaitForProcessExitAsync(Process process)
    {
        if (process.HasExited)
        {
            return Task.CompletedTask;
        }

        var tcs = new TaskCompletionSource<object?>();
        process.EnableRaisingEvents = true;
        process.Exited += (_, _) => tcs.TrySetResult(null);
        if (process.HasExited)
        {
            tcs.TrySetResult(null);
        }

        return tcs.Task;
    }

    private static string QuoteArgument(string value)
    {
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
