using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace PCRemote.SetupHost;

public partial class MainWindow : Window
{
    private enum SetupPage
    {
        Welcome,
        Directory,
        Group,
        Ready,
        Installing,
        Finish
    }

    private readonly DispatcherTimer _progressTimer;
    private static readonly TimeSpan MinimumInstallingStageDuration = TimeSpan.FromSeconds(2.2);
    private SetupPage _currentPage = SetupPage.Welcome;
    private bool _installSucceeded;
    private double _progressValue;
    private double _progressTarget;
    private string? _installError;
    private string? _installLogPath;
    private DateTime _installStageShownUtc;

    public MainWindow()
    {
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

        InstallDirTextBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "PC Remote");
        GroupNameTextBox.Text = "PC Remote";
        LaunchAfterInstallCheckBox.IsChecked = true;
        InstallStatusText.Text = SetupLocalization.Get("PreparingInstall");
        InstallPhaseText.Text = SetupLocalization.Get("PreparingInstall");
        SetProgress(0);

        SwitchPage(SetupPage.Welcome);
    }

    private void ApplyLocalization()
    {
        Title = SetupLocalization.Get("WindowTitle");
        ShellTitleText.Text = SetupLocalization.Get("ShellTitle");
        ProductTitleText.Text = SetupLocalization.Get("ProductTitle");
        ProductIntroText.Text = SetupLocalization.Get("ProductIntro");
        KeyPointsTitleText.Text = SetupLocalization.Get("KeyPointsTitle");
        KeyPoint1Text.Text = SetupLocalization.Get("KeyPoint1");
        KeyPoint2Text.Text = SetupLocalization.Get("KeyPoint2");
        KeyPoint3Text.Text = SetupLocalization.Get("KeyPoint3");
        SidebarFootnoteText.Text = SetupLocalization.Get("SidebarFootnote");
        WelcomeCardTitleText.Text = SetupLocalization.Get("WelcomeCardTitle");
        WelcomeBody1Text.Text = SetupLocalization.Get("WelcomeBody1");
        WelcomeBody2Text.Text = SetupLocalization.Get("WelcomeBody2");
        WelcomeHintText.Text = SetupLocalization.Get("WelcomeHint");
        VpnCheckBox.Content = SetupLocalization.Get("WelcomeCheckbox");
        DirectoryQuestionText.Text = SetupLocalization.Get("DirectoryQuestion");
        DirectoryDescriptionText.Text = SetupLocalization.Get("DirectoryDescription");
        GroupQuestionText.Text = SetupLocalization.Get("GroupQuestion");
        GroupDescriptionText.Text = SetupLocalization.Get("GroupDescription");
        ReadyQuestionText.Text = SetupLocalization.Get("ReadyQuestion");
        ReadyDescriptionText.Text = SetupLocalization.Get("ReadyDescription");
        InstallingQuestionText.Text = SetupLocalization.Get("InstallingQuestion");
        LaunchAfterInstallCheckBox.Content = SetupLocalization.Get("LaunchAfterInstall");
        BrowseInstallDirButton.Content = SetupLocalization.Get("Browse");
        BrowseGroupButton.Content = SetupLocalization.Get("Browse");
        BackButton.Content = SetupLocalization.Get("Back");
        CancelButton.Content = SetupLocalization.Get("Cancel");
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        switch (_currentPage)
        {
            case SetupPage.Directory:
                SwitchPage(SetupPage.Welcome);
                break;
            case SetupPage.Group:
                SwitchPage(SetupPage.Directory);
                break;
            case SetupPage.Ready:
                SwitchPage(SetupPage.Group);
                break;
        }
    }

    private async void NextButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ValidateCurrentPage())
        {
            return;
        }

        switch (_currentPage)
        {
            case SetupPage.Welcome:
                SwitchPage(SetupPage.Directory);
                break;
            case SetupPage.Directory:
                SwitchPage(SetupPage.Group);
                break;
            case SetupPage.Group:
                SwitchPage(SetupPage.Ready);
                break;
            case SetupPage.Ready:
                await StartInstallationAsync();
                break;
            case SetupPage.Finish:
                FinishAndClose();
                break;
        }
    }

    private void VpnCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_currentPage == SetupPage.Welcome)
        {
            UpdateButtons();
        }
    }

    private void BrowseInstallDir_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.FolderBrowserDialog
        {
            Description = SetupLocalization.Get("SelectInstallFolder"),
            SelectedPath = Directory.Exists(InstallDirTextBox.Text)
                ? InstallDirTextBox.Text
                : Path.GetDirectoryName(InstallDirTextBox.Text) ?? string.Empty
        };

        if (dialog.ShowDialog() == Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            InstallDirTextBox.Text = dialog.SelectedPath;
            ResetFooterHint();
        }
    }

    private void BrowseGroup_Click(object sender, RoutedEventArgs e)
    {
        var programsPath = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);

        using var dialog = new Forms.FolderBrowserDialog
        {
            Description = SetupLocalization.Get("SelectGroupFolder"),
            SelectedPath = Directory.Exists(programsPath) ? programsPath : string.Empty
        };

        if (dialog.ShowDialog() == Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            if (dialog.SelectedPath.StartsWith(programsPath, StringComparison.OrdinalIgnoreCase))
            {
                var relative = MakeRelativePath(programsPath, dialog.SelectedPath).Trim();
                GroupNameTextBox.Text = string.IsNullOrWhiteSpace(relative) || relative == "."
                    ? "PC Remote"
                    : relative;
            }
            else
            {
                GroupNameTextBox.Text = Path.GetFileName(dialog.SelectedPath.TrimEnd(Path.DirectorySeparatorChar));
            }

            ResetFooterHint();
        }
    }

    private void SwitchPage(SetupPage page)
    {
        _currentPage = page;

        WelcomePage.Visibility = page == SetupPage.Welcome ? Visibility.Visible : Visibility.Collapsed;
        DirectoryPage.Visibility = page == SetupPage.Directory ? Visibility.Visible : Visibility.Collapsed;
        GroupPage.Visibility = page == SetupPage.Group ? Visibility.Visible : Visibility.Collapsed;
        ReadyPage.Visibility = page == SetupPage.Ready ? Visibility.Visible : Visibility.Collapsed;
        InstallingPage.Visibility = page == SetupPage.Installing ? Visibility.Visible : Visibility.Collapsed;
        FinishPage.Visibility = page == SetupPage.Finish ? Visibility.Visible : Visibility.Collapsed;

        UpdateHeader();
        UpdateButtons();
    }

    private void UpdateHeader()
    {
        switch (_currentPage)
        {
            case SetupPage.Welcome:
                PageTitleText.Text = SetupLocalization.Get("PageWelcomeTitle");
                PageSubtitleText.Text = SetupLocalization.Get("PageWelcomeSubtitle");
                SetFooterHint(SetupLocalization.Get("FooterHintWelcome"), "TextSecondary");
                break;
            case SetupPage.Directory:
                PageTitleText.Text = SetupLocalization.Get("PageDirectoryTitle");
                PageSubtitleText.Text = SetupLocalization.Get("PageDirectorySubtitle");
                ResetFooterHint();
                break;
            case SetupPage.Group:
                PageTitleText.Text = SetupLocalization.Get("PageGroupTitle");
                PageSubtitleText.Text = SetupLocalization.Get("PageGroupSubtitle");
                ResetFooterHint();
                break;
            case SetupPage.Ready:
                PageTitleText.Text = SetupLocalization.Get("PageReadyTitle");
                PageSubtitleText.Text = SetupLocalization.Get("PageReadySubtitle");
                SummaryText.Text =
                    $"{SetupLocalization.Get("SummaryInstallDir")}:{Environment.NewLine}{InstallDirTextBox.Text}{Environment.NewLine}{Environment.NewLine}" +
                    $"{SetupLocalization.Get("SummaryGroup")}:{Environment.NewLine}{GroupNameTextBox.Text}";
                ResetFooterHint();
                break;
            case SetupPage.Installing:
                PageTitleText.Text = SetupLocalization.Get("PageInstallingTitle");
                PageSubtitleText.Text = SetupLocalization.Get("PageInstallingSubtitle");
                SetFooterHint(SetupLocalization.Get("FooterHintInstalling"), "TextSecondary");
                break;
            case SetupPage.Finish:
                PageTitleText.Text = _installSucceeded
                    ? SetupLocalization.Get("PageFinishSuccessTitle")
                    : SetupLocalization.Get("PageFinishFailTitle");
                PageSubtitleText.Text = _installSucceeded
                    ? SetupLocalization.Get("PageFinishSuccessSubtitle")
                    : SetupLocalization.Get("PageFinishFailSubtitle");
                SetFooterHint(
                    _installSucceeded
                        ? SetupLocalization.Get("FooterHintFinishSuccess")
                        : SetupLocalization.Get("FooterHintFinishFail"),
                    _installSucceeded ? "TextSecondary" : "DangerBrush");
                break;
        }
    }

    private void UpdateButtons()
    {
        BackButton.Visibility = _currentPage is SetupPage.Directory or SetupPage.Group or SetupPage.Ready
            ? Visibility.Visible
            : Visibility.Collapsed;

        CancelButton.Visibility = _currentPage == SetupPage.Finish ? Visibility.Collapsed : Visibility.Visible;
        CancelButton.IsEnabled = _currentPage != SetupPage.Installing;

        NextButton.Visibility = Visibility.Visible;
        NextButton.IsEnabled = _currentPage != SetupPage.Installing;
        NextButton.Content = _currentPage switch
        {
            SetupPage.Ready => SetupLocalization.Get("Install"),
            SetupPage.Finish => SetupLocalization.Get("Finish"),
            _ => SetupLocalization.Get("Next")
        };

        if (_currentPage == SetupPage.Welcome)
        {
            NextButton.IsEnabled = VpnCheckBox.IsChecked == true;
        }
    }

    private async Task StartInstallationAsync()
    {
        _installSucceeded = false;
        _installError = null;
        _installLogPath = null;
        InstallErrorText.Visibility = Visibility.Collapsed;
        _progressValue = 0;
        _progressTarget = 12;
        InstallStatusText.Text = SetupLocalization.Get("PreparingInstall");
        InstallPhaseText.Text = SetupLocalization.Get("PreparingInstall");
        SetProgress(8);

        SwitchPage(SetupPage.Installing);
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);

        _installStageShownUtc = DateTime.UtcNow;
        _progressTimer.Start();

        try
        {
            await RunInnerInstallerAsync();
            await EnsureMinimumInstallingStageAsync();
            await FinishProgressAsync();
            _progressTimer.Stop();
            InstallStatusText.Text = SetupLocalization.Get("InstallCompleted");
            InstallPhaseText.Text = SetupLocalization.Get("InstallCompleted");
            _installSucceeded = true;
            PrepareFinishState();
        }
        catch (Exception ex)
        {
            _progressTimer.Stop();
            _installSucceeded = false;
            _installError = ex.Message;
            PrepareFinishState();
        }

        SwitchPage(SetupPage.Finish);
    }

    private async Task RunInnerInstallerAsync()
    {
        var resourceName = Assembly.GetExecutingAssembly()
            .GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith("PCRemoteInnerSetup.exe", StringComparison.OrdinalIgnoreCase));

        if (resourceName is null)
        {
            throw new InvalidOperationException(SetupLocalization.Get("InnerSetupMissing"));
        }

        var tempDir = Path.Combine(Path.GetTempPath(), "PCRemoteSetup", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        var innerSetupPath = Path.Combine(tempDir, "PCRemoteInnerSetup.exe");
        _installLogPath = Path.Combine(tempDir, "install.log");

        using (var resourceStream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
                                     ?? throw new InvalidOperationException(SetupLocalization.Get("InnerSetupStreamMissing")))
        using (var fileStream = File.Create(innerSetupPath))
        {
            await resourceStream.CopyToAsync(fileStream);
        }

        var args =
            $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /DIR={QuoteArg(InstallDirTextBox.Text)} /GROUP={QuoteArg(GroupNameTextBox.Text)} /LOG={QuoteArg(_installLogPath)}";

        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = innerSetupPath,
            Arguments = args,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = tempDir
        });

        if (process is null)
        {
            throw new InvalidOperationException(SetupLocalization.Get("InnerSetupStartFailed"));
        }

        EnsureProgressTarget(24);

        while (!process.HasExited)
        {
            await Task.Delay(350);
            Dispatcher.Invoke(UpdateInstallStatusFromLog);
        }

        await WaitForProcessExitAsync(process);

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(SetupLocalization.Format("InnerSetupExitCode", process.ExitCode));
        }
    }

    private void UpdateInstallStatusFromLog()
    {
        if (string.IsNullOrWhiteSpace(_installLogPath) || !File.Exists(_installLogPath))
        {
            return;
        }

        try
        {
            var line = File.ReadLines(_installLogPath)
                .Reverse()
                .FirstOrDefault(static l => !string.IsNullOrWhiteSpace(l));

            if (line is null)
            {
                return;
            }

            if (line.IndexOf("Saving uninstall information", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                InstallStatusText.Text = SetupLocalization.Get("SavingUninstallInfo");
                InstallPhaseText.Text = SetupLocalization.Get("SavingUninstallInfo");
                EnsureProgressTarget(94);
            }
            else if (line.IndexOf("Registering", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                InstallStatusText.Text = SetupLocalization.Get("RegisteringSystemSettings");
                InstallPhaseText.Text = SetupLocalization.Get("RegisteringSystemSettings");
                EnsureProgressTarget(84);
            }
            else if (line.IndexOf("Starting the installation process", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                InstallStatusText.Text = SetupLocalization.Get("StartingInnerSetup");
                InstallPhaseText.Text = SetupLocalization.Get("StartingInnerSetup");
                EnsureProgressTarget(32);
            }
            else if (line.IndexOf("Create", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     line.IndexOf("Extract", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     line.IndexOf("Installing", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                InstallStatusText.Text = SetupLocalization.Get("CopyingFiles");
                InstallPhaseText.Text = SetupLocalization.Get("CopyingFiles");
                EnsureProgressTarget(68);
            }
        }
        catch
        {
            // Install log can be temporarily locked by the inner setup.
        }
    }

    private void PrepareFinishState()
    {
        if (_installSucceeded)
        {
            FinishBadge.Background = FindBrush("SuccessBrush");
            FinishBadgeText.Text = "✓";
            FinishTitleText.Text = SetupLocalization.Get("FinishSuccessTitle");
            FinishBodyText.Text = SetupLocalization.Get("FinishSuccessBody");
            LaunchAfterInstallCheckBox.Visibility = Visibility.Visible;
        }
        else
        {
            FinishBadge.Background = FindBrush("DangerBrush");
            FinishBadgeText.Text = "!";
            FinishTitleText.Text = SetupLocalization.Get("FinishFailTitle");
            FinishBodyText.Text = string.IsNullOrWhiteSpace(_installError)
                ? SetupLocalization.Get("FinishFailBody")
                : $"{SetupLocalization.Get("FinishFailBody")}{Environment.NewLine}{Environment.NewLine}{_installError}";
            LaunchAfterInstallCheckBox.Visibility = Visibility.Collapsed;
            InstallErrorText.Visibility = Visibility.Visible;
            InstallErrorText.Text = _installError ?? SetupLocalization.Get("UnknownInstallError");
        }
    }

    private void ProgressTimer_Tick(object? sender, EventArgs e)
    {
        AdvanceFallbackInstallingProgress();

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

    private void AdvanceFallbackInstallingProgress()
    {
        if (_currentPage != SetupPage.Installing || _installStageShownUtc == default)
        {
            return;
        }

        var elapsed = DateTime.UtcNow - _installStageShownUtc;

        if (elapsed >= TimeSpan.FromMilliseconds(700))
        {
            EnsureProgressTarget(36);
        }

        if (elapsed >= TimeSpan.FromMilliseconds(1400))
        {
            EnsureProgressTarget(54);
        }

        if (elapsed >= TimeSpan.FromMilliseconds(2000))
        {
            EnsureProgressTarget(72);
        }
    }

    private bool ValidateCurrentPage()
    {
        switch (_currentPage)
        {
            case SetupPage.Welcome when VpnCheckBox.IsChecked != true:
                SetFooterHint(SetupLocalization.Get("ValidationWelcome"), "DangerBrush");
                return false;
            case SetupPage.Directory when string.IsNullOrWhiteSpace(InstallDirTextBox.Text) || !Path.IsPathRooted(InstallDirTextBox.Text):
                SetFooterHint(SetupLocalization.Get("ValidationDirectory"), "DangerBrush");
                return false;
            case SetupPage.Group when string.IsNullOrWhiteSpace(GroupNameTextBox.Text):
                SetFooterHint(SetupLocalization.Get("ValidationGroup"), "DangerBrush");
                return false;
        }

        ResetFooterHint();
        return true;
    }

    private void SetFooterHint(string text, string brushKey)
    {
        FooterHintText.Text = text;
        FooterHintText.Foreground = FindBrush(brushKey);
    }

    private void ResetFooterHint()
    {
        SetFooterHint(SetupLocalization.Get("FooterHintDefault"), "TextSecondary");
    }

    private void InstallProgressTrack_SizeChanged(object sender, SizeChangedEventArgs e)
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
        InstallPercentText.Text = $"{Math.Round(percent)}%";

        if (InstallProgressTrack.ActualWidth <= 0)
        {
            return;
        }

        InstallProgressFill.Width = InstallProgressTrack.ActualWidth * (percent / 100d);
    }

    private async Task EnsureMinimumInstallingStageAsync()
    {
        var remaining = MinimumInstallingStageDuration - (DateTime.UtcNow - _installStageShownUtc);
        if (remaining <= TimeSpan.Zero)
        {
            return;
        }

        await Task.Delay(remaining);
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

    private static string MakeRelativePath(string basePath, string targetPath)
    {
        var normalizedBase = EnsureTrailingSeparator(Path.GetFullPath(basePath));
        var normalizedTarget = Path.GetFullPath(targetPath);

        var baseUri = new Uri(normalizedBase, UriKind.Absolute);
        var targetUri = new Uri(normalizedTarget, UriKind.Absolute);
        var relativeUri = baseUri.MakeRelativeUri(targetUri);
        var relativePath = Uri.UnescapeDataString(relativeUri.ToString())
            .Replace('/', Path.DirectorySeparatorChar);

        return string.IsNullOrWhiteSpace(relativePath) ? "." : relativePath;
    }

    private static string EnsureTrailingSeparator(string path)
    {
        if (path.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) ||
            path.EndsWith(Path.AltDirectorySeparatorChar.ToString(), StringComparison.Ordinal))
        {
            return path;
        }

        return path + Path.DirectorySeparatorChar;
    }

    private SolidColorBrush FindBrush(string key)
    {
        return (SolidColorBrush)FindResource(key);
    }

    private void FinishAndClose()
    {
        if (_installSucceeded && LaunchAfterInstallCheckBox.IsChecked == true)
        {
            var appPath = Path.Combine(InstallDirTextBox.Text, "PCRemote.exe");
            if (File.Exists(appPath))
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = appPath,
                        UseShellExecute = true
                    });
                }
                catch
                {
                    // Installation succeeded even if the app could not be launched immediately.
                }
            }
        }

        Close();
    }

    private static string QuoteArg(string value)
    {
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
