using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using MediaBrush = System.Windows.Media.Brush;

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
    private SetupPage _currentPage = SetupPage.Welcome;
    private bool _installSucceeded;
    private int _progressValue;
    private string? _installError;
    private string? _installLogPath;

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
        InstallDirTextBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "PC Remote");
        GroupNameTextBox.Text = "PC Remote";
        LaunchAfterInstallCheckBox.IsChecked = true;

        SwitchPage(SetupPage.Welcome);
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
            Description = "Выберите папку установки PC Remote",
            UseDescriptionForTitle = true,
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
            Description = "Выберите папку меню «Пуск» для ярлыков PC Remote",
            UseDescriptionForTitle = true,
            SelectedPath = Directory.Exists(programsPath) ? programsPath : string.Empty
        };

        if (dialog.ShowDialog() == Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            if (dialog.SelectedPath.StartsWith(programsPath, StringComparison.OrdinalIgnoreCase))
            {
                var relative = Path.GetRelativePath(programsPath, dialog.SelectedPath).Trim();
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

        UpdateStepIndicators();
        UpdateHeader();
        UpdateButtons();
    }

    private void UpdateHeader()
    {
        switch (_currentPage)
        {
            case SetupPage.Welcome:
                PageTitleText.Text = "Проверка перед установкой";
                PageSubtitleText.Text = "Убедимся, что первый запуск пройдёт без лишних сетевых конфликтов.";
                FooterHintText.Text = "Перед продолжением лучше временно отключить VPN и Proxy.";
                FooterHintText.Foreground = FindBrush("TextSecondary");
                break;
            case SetupPage.Directory:
                PageTitleText.Text = "Папка установки";
                PageSubtitleText.Text = "Выберите место, куда будет установлен PC Remote.";
                ResetFooterHint();
                break;
            case SetupPage.Group:
                PageTitleText.Text = "Ярлыки в меню «Пуск»";
                PageSubtitleText.Text = "Настройте папку для ярлыков, сохраняя прежнее поведение установки.";
                ResetFooterHint();
                break;
            case SetupPage.Ready:
                PageTitleText.Text = "Всё готово";
                PageSubtitleText.Text = "Проверьте параметры и запустите установку.";
                SummaryText.Text =
                    $"Папка установки:{Environment.NewLine}{InstallDirTextBox.Text}{Environment.NewLine}{Environment.NewLine}" +
                    $"Папка в меню «Пуск»:{Environment.NewLine}{GroupNameTextBox.Text}";
                ResetFooterHint();
                break;
            case SetupPage.Installing:
                PageTitleText.Text = "Установка";
                PageSubtitleText.Text = "Подождите, пока PC Remote устанавливается на ваш компьютер.";
                FooterHintText.Text = "Во время установки окно лучше не закрывать.";
                FooterHintText.Foreground = FindBrush("TextSecondary");
                break;
            case SetupPage.Finish:
                PageTitleText.Text = _installSucceeded ? "Готово" : "Установка прервана";
                PageSubtitleText.Text = _installSucceeded
                    ? "PC Remote готов к первому запуску."
                    : "Внутренний setup не смог завершить установку.";
                FooterHintText.Text = _installSucceeded
                    ? "Можно сразу запустить приложение."
                    : "Проверьте сообщение об ошибке и попробуйте снова.";
                FooterHintText.Foreground = _installSucceeded
                    ? FindBrush("TextSecondary")
                    : FindBrush("DangerBrush");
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
            SetupPage.Ready => "Установить",
            SetupPage.Finish => "Готово",
            _ => "Далее"
        };

        if (_currentPage == SetupPage.Welcome)
        {
            NextButton.IsEnabled = VpnCheckBox.IsChecked == true;
        }
    }

    private void UpdateStepIndicators()
    {
        StepWelcome.Background = PageBrush(SetupPage.Welcome);
        StepDirectory.Background = PageBrush(SetupPage.Directory);
        StepGroup.Background = PageBrush(SetupPage.Group);
        StepReady.Background = PageBrush(SetupPage.Ready);
        StepInstalling.Background = PageBrush(SetupPage.Installing);
        StepFinish.Background = PageBrush(SetupPage.Finish);
    }

    private MediaBrush PageBrush(SetupPage page)
    {
        if (_currentPage == page)
        {
            return FindBrush("Accent");
        }

        if ((int)_currentPage > (int)page)
        {
            return FindBrush("BgSurfaceSoft");
        }

        return FindBrush("BgSurface");
    }

    private static string QuoteArg(string value)
    {
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private async Task StartInstallationAsync()
    {
        _installSucceeded = false;
        _installError = null;
        _installLogPath = null;
        InstallErrorText.Visibility = Visibility.Collapsed;
        InstallProgressBar.Value = 8;
        _progressValue = 8;
        InstallStatusText.Text = "Подготавливаем установку...";
        _progressTimer.Start();

        SwitchPage(SetupPage.Installing);

        try
        {
            await RunInnerInstallerAsync();

            _progressTimer.Stop();
            InstallProgressBar.Value = 100;
            InstallStatusText.Text = "Установка завершена.";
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
            throw new InvalidOperationException("Во внутренний setup не был встроен установочный движок.");
        }

        var tempDir = Path.Combine(Path.GetTempPath(), "PCRemoteSetup", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        var innerSetupPath = Path.Combine(tempDir, "PCRemoteInnerSetup.exe");
        _installLogPath = Path.Combine(tempDir, "install.log");

        await using (var resourceStream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
                           ?? throw new InvalidOperationException("Не удалось открыть встроенный установщик."))
        await using (var fileStream = File.Create(innerSetupPath))
        {
            await resourceStream.CopyToAsync(fileStream);
        }

        var args =
            $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /DIR={QuoteArg(InstallDirTextBox.Text)} /GROUP={QuoteArg(GroupNameTextBox.Text)} /LOG={QuoteArg(_installLogPath)}";

        var process = Process.Start(new ProcessStartInfo
        {
            FileName = innerSetupPath,
            Arguments = args,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = tempDir
        });

        if (process is null)
        {
            throw new InvalidOperationException("Не удалось запустить внутренний установщик.");
        }

        while (!process.HasExited)
        {
            await Task.Delay(350);
            Dispatcher.Invoke(UpdateInstallStatusFromLog);
        }

        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Внутренний установщик завершился с кодом {process.ExitCode}.");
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

            if (line.Contains("Saving uninstall information", StringComparison.OrdinalIgnoreCase))
            {
                InstallStatusText.Text = "Сохраняем данные удаления...";
            }
            else if (line.Contains("Registering", StringComparison.OrdinalIgnoreCase))
            {
                InstallStatusText.Text = "Настраиваем системные параметры...";
            }
            else if (line.Contains("Starting the installation process", StringComparison.OrdinalIgnoreCase))
            {
                InstallStatusText.Text = "Запускаем внутренний setup...";
            }
            else if (line.Contains("Create", StringComparison.OrdinalIgnoreCase) ||
                     line.Contains("Extract", StringComparison.OrdinalIgnoreCase) ||
                     line.Contains("Installing", StringComparison.OrdinalIgnoreCase))
            {
                InstallStatusText.Text = "Копируем файлы приложения...";
            }
        }
        catch
        {
            // Log file can be transiently locked; ignore and continue.
        }
    }

    private void PrepareFinishState()
    {
        if (_installSucceeded)
        {
            FinishBadge.Background = FindBrush("SuccessBrush");
            FinishBadgeText.Text = "✓";
            FinishTitleText.Text = "Установка завершена";
            FinishBodyText.Text = "PC Remote был успешно установлен на ваш компьютер.";
            LaunchAfterInstallCheckBox.Visibility = Visibility.Visible;
        }
        else
        {
            FinishBadge.Background = FindBrush("DangerBrush");
            FinishBadgeText.Text = "!";
            FinishTitleText.Text = "Установка не завершена";
            FinishBodyText.Text = string.IsNullOrWhiteSpace(_installError)
                ? "Не удалось завершить установку."
                : "Не удалось завершить установку." + Environment.NewLine + Environment.NewLine + _installError;
            LaunchAfterInstallCheckBox.Visibility = Visibility.Collapsed;
            InstallErrorText.Visibility = Visibility.Visible;
            InstallErrorText.Text = _installError ?? "Неизвестная ошибка установки.";
        }
    }

    private void ProgressTimer_Tick(object? sender, EventArgs e)
    {
        if (_progressValue >= 92)
        {
            return;
        }

        _progressValue += _progressValue < 40 ? 3 : 1;
        InstallProgressBar.Value = _progressValue;
    }

    private bool ValidateCurrentPage()
    {
        switch (_currentPage)
        {
            case SetupPage.Welcome:
                if (VpnCheckBox.IsChecked != true)
                {
                    SetFooterHint("Нужно подтвердить, что вы понимаете ограничения VPN и Proxy.", "DangerBrush");
                    return false;
                }

                break;
            case SetupPage.Directory:
                if (string.IsNullOrWhiteSpace(InstallDirTextBox.Text) || !Path.IsPathRooted(InstallDirTextBox.Text))
                {
                    SetFooterHint("Укажите корректную абсолютную папку установки.", "DangerBrush");
                    return false;
                }

                break;
            case SetupPage.Group:
                if (string.IsNullOrWhiteSpace(GroupNameTextBox.Text))
                {
                    SetFooterHint("Укажите имя папки для ярлыков меню «Пуск».", "DangerBrush");
                    return false;
                }

                break;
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
        FooterHintText.Text = "Содержимое установки сохранено, меняется только внешний вид shell-окна.";
        FooterHintText.Foreground = FindBrush("TextSecondary");
    }

    private MediaBrush FindBrush(string key)
    {
        return (MediaBrush)FindResource(key);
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
                    // Ignore launch failures; installation itself succeeded.
                }
            }
        }

        Close();
    }
}
