using Microsoft.Win32;
using PCRemote.Core.Localization;
using PCRemote.Core.Logging;
using PCRemote.Core.Networking;
using PCRemote.Core.Models;
using PCRemote.Core.Security;
using PCRemote.WPF.IPC;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.ServiceProcess;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Brushes = System.Windows.Media.Brushes;
using Forms = System.Windows.Forms;

namespace PCRemote.WPF;

public partial class MainWindow : Window
{
    public event Action? ServiceStatusChanged;

    private readonly DispatcherTimer _statusTimer = new();
    private readonly FileLogger _logger = new();
    private readonly HttpClient _http = new()
    {
        Timeout = TimeSpan.FromSeconds(3)
    };

    private Forms.NotifyIcon? _trayIcon;
    private TrayMenuWindow? _trayMenu;
    private bool _isExitRequested;
    private bool _networkReady;
    private bool _isRefreshingNetwork;

    private NetworkDisplayState _networkDisplayState = NetworkDisplayState.WaitingForNetwork;
    private NetworkInfo _lastNetworkInfo = new();
    private string _lastExternalIp = string.Empty;
    private string _lastCountryCode = string.Empty;
    private readonly ObservableCollection<TrustedDeviceRow> _trustedDeviceRows = [];
    private readonly List<TrustedDevice> _trustedDeviceCache = [];
    private readonly SemaphoreSlim _trustedDevicesRefreshGate = new(1, 1);
    private int _trustedDevicesRefreshQueued;

    public MainWindow()
    {
        InitializeComponent();
        TrustedDevicesList.ItemsSource = _trustedDeviceRows;
        TrustedDevicesScrollViewer.SizeChanged += (_, _) => UpdateTrustedDevicesScrollHints();
        InitializeTray();

        LocalizationManager.LanguageChanged += OnLanguageChanged;
        ApplyLocalization();
    }

    public enum ServiceState
    {
        Unknown,
        Running,
        Stopped,
        Restarting
    }

    private enum NetworkDisplayState
    {
        WaitingForNetwork,
        Ready,
        Unavailable
    }

    public ServiceState CurrentServiceState { get; private set; }

    private void InitializeTray()
    {
        _trayIcon = new Forms.NotifyIcon();
        ApplyTrayLocalization();

        var stream = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/icon.ico"));
        _trayIcon.Icon = new System.Drawing.Icon(stream.Stream);
        _trayIcon.Visible = true;
        _trayIcon.MouseUp += TrayIcon_MouseUp;
    }

    private void ApplyLocalization()
    {
        Title = LocalizationManager.GetString(StringKeys.ProductName);
        WindowTitleText.Text = LocalizationManager.GetString(StringKeys.ProductName);
        LanguageButton.ToolTip = LocalizationManager.GetString(StringKeys.LanguageButtonToolTip);
        GuideButton.ToolTip = LocalizationManager.GetString(StringKeys.GuideButtonToolTip);

        ServiceStatusSectionTitleText.Text = LocalizationManager.GetString(StringKeys.ServiceStatusSectionTitle);
        RestartServiceButton.Content = LocalizationManager.GetString(StringKeys.RestartButton);
        StopServiceButton.Content = LocalizationManager.GetString(StringKeys.StopButton);

        NetworkSectionTitleText.Text = LocalizationManager.GetString(StringKeys.NetworkSectionTitle);
        ExternalIpLabelRun.Text = $"{LocalizationManager.GetString(StringKeys.ExternalIpLabel)} ";
        PortText.Text = LocalizationManager.GetString(StringKeys.PortLabelFormat, 5055);
        RefreshNetworkActionText.Text = LocalizationManager.GetString(StringKeys.RefreshAction);

        SecuritySectionTitleText.Text = LocalizationManager.GetString(StringKeys.SecuritySectionTitle);
        ShowQrButton.Content = LocalizationManager.GetString(StringKeys.ShowQrButton);
        ResetPairingsButton.Content = LocalizationManager.GetString(StringKeys.ResetPairingsButton);
        PairingWindowNoticeText.Text = LocalizationManager.GetString(StringKeys.PairingWindowNotice);
        TrustedDevicesSectionTitleText.Text = LocalizationManager.GetString(StringKeys.TrustedDevicesSectionTitle);
        DeviceNameHeaderText.Text = LocalizationManager.GetString(StringKeys.DeviceNameColumnHeader);
        FirstPairedHeaderText.Text = LocalizationManager.GetString(StringKeys.FirstPairedColumnHeader);
        LastAccessHeaderText.Text = LocalizationManager.GetString(StringKeys.LastAccessColumnHeader);
        ApplyTrayLocalization();
        RenderTrustedDevices();
        UpdateLocalStatusUI();
        UpdateNetworkUi();
    }

    private void ApplyTrayLocalization()
    {
        if (_trayIcon != null)
            _trayIcon.Text = LocalizationManager.GetString(StringKeys.ProductName);
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        CheckServiceStatus();
        StartBackgroundTask(RefreshAllNetworkWithRetryAsync, "Initial network refresh");
        StartBackgroundTask(() => RefreshTrustedDevicesAsync(), "Initial trusted devices refresh");

        _statusTimer.Interval = TimeSpan.FromSeconds(3);
        _statusTimer.Tick += async (_, _) =>
        {
            try
            {
                CheckServiceStatus();

                var net = NetworkUtils.GetNetworkInfo();
                var hasLocal = !string.IsNullOrWhiteSpace(net.IP) && net.IP != "0.0.0.0";

                if (!hasLocal || !_networkReady)
                    await RefreshAllNetworkWithRetryAsync();
            }
            catch (Exception ex)
            {
                LogError("Status timer refresh failed", ex);
            }
        };

        _statusTimer.Start();

        if (App.IsAutoStart)
            Hide();
    }

    private void CheckServiceStatus()
    {
        try
        {
            using var sc = new ServiceController("PCRemoteService");
            sc.Refresh();

            CurrentServiceState = sc.Status == ServiceControllerStatus.Running
                ? ServiceState.Running
                : ServiceState.Stopped;
        }
        catch
        {
            CurrentServiceState = ServiceState.Unknown;
        }

        UpdateLocalStatusUI();
        ServiceStatusChanged?.Invoke();

        _statusTimer.Interval = CurrentServiceState == ServiceState.Restarting
            ? TimeSpan.FromMilliseconds(500)
            : TimeSpan.FromSeconds(2);
    }

    private async Task<IpFullInfo?> GetExternalInfoAsync()
    {
        var urls = new[]
        {
            "https://ipinfo.io/json",
            "https://api.ipify.org?format=json",
            "https://ipapi.co/json/"
        };

        foreach (var url in urls)
        {
            try
            {
                var json = await _http.GetStringAsync(url);

                if (url.Contains("ip-api", StringComparison.Ordinal))
                {
                    var data = JsonSerializer.Deserialize<IpFullInfo>(json);
                    if (data != null && !string.IsNullOrWhiteSpace(data.query))
                        return data;
                }

                if (url.Contains("ipinfo", StringComparison.Ordinal))
                {
                    var doc = JsonDocument.Parse(json);
                    return new IpFullInfo
                    {
                        query = doc.RootElement.GetProperty("ip").GetString(),
                        countryCode = doc.RootElement.GetProperty("country").GetString()
                    };
                }

                if (url.Contains("ipify", StringComparison.Ordinal))
                {
                    var doc = JsonDocument.Parse(json);
                    return new IpFullInfo
                    {
                        query = doc.RootElement.GetProperty("ip").GetString(),
                        countryCode = "--"
                    };
                }

                if (url.Contains("ipapi.co", StringComparison.Ordinal))
                {
                    var doc = JsonDocument.Parse(json);
                    return new IpFullInfo
                    {
                        query = doc.RootElement.GetProperty("ip").GetString(),
                        countryCode = doc.RootElement.GetProperty("country_code").GetString()
                    };
                }
            }
            catch
            {
            }
        }

        return null;
    }

    private async Task RefreshAllNetworkWithRetryAsync()
    {
        if (_isRefreshingNetwork)
            return;

        _isRefreshingNetwork = true;
        _networkReady = false;
        _networkDisplayState = NetworkDisplayState.WaitingForNetwork;
        UpdateNetworkUi();

        try
        {
            for (var i = 0; i < 30; i++)
            {
                var data = await GetExternalInfoAsync();
                var net = NetworkUtils.GetNetworkInfo();

                var hasLocal = !string.IsNullOrWhiteSpace(net.IP) && net.IP != "0.0.0.0";
                var externalIp = data?.query;
                var hasExternal = !string.IsNullOrWhiteSpace(externalIp);

                if (hasLocal && hasExternal)
                {
                    _networkReady = true;
                    _networkDisplayState = NetworkDisplayState.Ready;
                    _lastNetworkInfo = net;
                    _lastExternalIp = externalIp!;
                    _lastCountryCode = data?.countryCode ?? "--";
                    UpdateNetworkUi();
                    return;
                }

                await Task.Delay(1000);
            }

            _networkDisplayState = NetworkDisplayState.Unavailable;
            UpdateNetworkUi();
        }
        finally
        {
            _isRefreshingNetwork = false;
        }
    }

    private void UpdateNetworkUi()
    {
        if (!IsDispatcherAvailable)
            return;

        Dispatcher.Invoke(() =>
        {
            PortText.Text = LocalizationManager.GetString(StringKeys.PortLabelFormat, 5055);

            if (_networkDisplayState == NetworkDisplayState.Ready)
            {
                IpValue.Text = _lastExternalIp;
                CountryCode.Text = _lastCountryCode;
                IpValue.Foreground = GetIpColor(_lastExternalIp, _lastNetworkInfo.IP ?? string.Empty);
                IpTextlocal.Text = LocalizationManager.GetString(StringKeys.LocalIpLabelFormat, _lastNetworkInfo.IP ?? string.Empty);
                MAC.Text = LocalizationManager.GetString(StringKeys.MacAddressLabelFormat, _lastNetworkInfo.MAC ?? string.Empty);
                InterfaceTypeText.Text = LocalizationManager.GetString(StringKeys.InterfaceLabelFormat, _lastNetworkInfo.Type ?? string.Empty);
                return;
            }

            CountryCode.Text = string.Empty;
            IpTextlocal.Text = LocalizationManager.GetString(StringKeys.LocalIpLabelFormat, "...");
            MAC.Text = LocalizationManager.GetString(StringKeys.MacAddressLabelFormat, "...");
            InterfaceTypeText.Text = LocalizationManager.GetString(StringKeys.InterfaceLabelFormat, "...");

            if (_networkDisplayState == NetworkDisplayState.WaitingForNetwork)
            {
                IpValue.Text = LocalizationManager.GetString(StringKeys.WaitingForNetwork);
                IpValue.Foreground = (System.Windows.Media.Brush)FindResource("TextPrimary");
                return;
            }

            IpValue.Text = LocalizationManager.GetString(StringKeys.NoNetwork);
            IpValue.Foreground = Brushes.Red;
        });
    }

    public async Task RefreshTrustedDevicesAsync(bool showError = false)
    {
        Interlocked.Exchange(ref _trustedDevicesRefreshQueued, 1);

        if (!await _trustedDevicesRefreshGate.WaitAsync(0))
            return;

        try
        {
            var shouldShowError = showError;

            while (Interlocked.Exchange(ref _trustedDevicesRefreshQueued, 0) == 1)
            {
                await RefreshTrustedDevicesCoreAsync(shouldShowError);
                shouldShowError = false;
            }
        }
        finally
        {
            _trustedDevicesRefreshGate.Release();
        }
    }

    private async Task RefreshTrustedDevicesCoreAsync(bool showError)
    {
        if (!CanUseSecurityActions)
        {
            _trustedDeviceCache.Clear();
            RenderTrustedDevices();
            return;
        }

        try
        {
            var devices = await ServiceControlClient.GetTrustedDevicesAsync();

            _trustedDeviceCache.Clear();
            _trustedDeviceCache.AddRange(devices);
            RenderTrustedDevices();
        }
        catch (Exception ex)
        {
            _trustedDeviceCache.Clear();
            RenderTrustedDevices();

            if (showError)
            {
                ShowLoggedMessage(
                    LocalizationManager.GetString(StringKeys.SecurityOperationFailedMessage),
                    "Trusted devices refresh failed",
                    ex);
            }
            else
            {
                LogError("Trusted devices refresh failed", ex);
            }
        }
    }

    private void RenderTrustedDevices()
    {
        if (!IsDispatcherAvailable)
            return;

        Dispatcher.Invoke(() =>
        {
            _trustedDeviceRows.Clear();

            foreach (var device in _trustedDeviceCache
                         .OrderBy(d => d.DeviceName, StringComparer.CurrentCultureIgnoreCase))
            {
                _trustedDeviceRows.Add(new TrustedDeviceRow
                {
                    DeviceId = device.DeviceId,
                    DeviceName = device.DeviceName,
                    CreatedAtText = FormatDeviceDate(device.CreatedAtUtc),
                    LastSeenText = FormatDeviceDate(device.LastSeenAtUtc),
                    RemoveButtonText = LocalizationManager.GetString(StringKeys.RemoveDeviceButton)
                });
            }

            TrustedDevicesEmptyText.Text = _trustedDeviceRows.Count == 0
                ? GetTrustedDevicesEmptyStateText()
                : string.Empty;

            Dispatcher.BeginInvoke(
                new Action(UpdateTrustedDevicesScrollHints),
                DispatcherPriority.Loaded);
        });
    }

    private string GetTrustedDevicesEmptyStateText()
    {
        return CanUseSecurityActions
            ? LocalizationManager.GetString(StringKeys.TrustedDevicesEmptyState)
            : LocalizationManager.GetString(StringKeys.SecurityServiceUnavailableMessage);
    }

    private string FormatDeviceDate(DateTime utcValue)
    {
        if (utcValue == default)
            return "—";

        return utcValue
            .ToLocalTime()
            .ToString("g", LocalizationManager.CurrentCulture);
    }

    private static bool IsBadIp(string ip)
    {
        if (string.IsNullOrWhiteSpace(ip))
            return true;

        var parts = ip.Split('.');
        if (parts.Length != 4)
            return true;

        if (!int.TryParse(parts[0], out var a) || !int.TryParse(parts[1], out var b))
            return true;

        return a == 10 ||
               (a == 172 && b is >= 16 and <= 31) ||
               (a == 100 && b is >= 64 and <= 127) ||
               (a == 169 && b == 254) ||
               a == 127 ||
               a == 0 ||
               a >= 224 ||
               (a == 198 && (b == 18 || b == 19)) ||
               (a == 192 && b == 0);
    }

    private static System.Windows.Media.Brush GetIpColor(string externalIp, string localIp)
    {
        if (IsBadIp(externalIp))
            return Brushes.Red;

        if (localIp.StartsWith("10.", StringComparison.Ordinal))
            return Brushes.Orange;

        return Brushes.LimeGreen;
    }

    private async void RefreshNetwork_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await RefreshAllNetworkWithRetryAsync();
        }
        catch (Exception ex)
        {
            ShowUnexpectedErrorDialog(ex, "Network refresh failed");
        }
    }

    private async void RestartService_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            CurrentServiceState = ServiceState.Restarting;
            UpdateLocalStatusUI();
            ServiceStatusChanged?.Invoke();

            RunElevated("restart-service");
            await Task.Delay(1500);
            CheckServiceStatus();
        }
        catch (Exception ex)
        {
            ShowUnexpectedErrorDialog(ex, "Restart service command failed");
        }
    }

    private void StopService_Click(object sender, RoutedEventArgs e)
    {
        RunElevated("stop-service");
    }

    private async void ResetPairings_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureServiceAvailableForSecurityAction())
            return;

        var confirmed = ShowConfirmationDialog(
            LocalizationManager.GetString(StringKeys.ResetPairingsButton),
            LocalizationManager.GetString(StringKeys.ResetPairingsConfirmation),
            LocalizationManager.GetString(StringKeys.ResetPairingsButton));

        if (!confirmed)
            return;

        try
        {
            await ServiceControlClient.ResetSecurityAsync();
            await RefreshTrustedDevicesAsync();
        }
        catch (Exception ex)
        {
            ShowLoggedMessage(
                LocalizationManager.GetString(StringKeys.SecurityOperationFailedMessage),
                "Reset pairings failed",
                ex);
        }
    }

    private async void RemoveTrustedDevice_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureServiceAvailableForSecurityAction())
            return;

        if (sender is not FrameworkElement { Tag: string deviceId } ||
            string.IsNullOrWhiteSpace(deviceId))
        {
            return;
        }

        var device = _trustedDeviceRows.FirstOrDefault(x => x.DeviceId == deviceId);
        if (device == null)
            return;

        var confirmed = ShowConfirmationDialog(
            LocalizationManager.GetString(StringKeys.RemoveDeviceButton),
            LocalizationManager.GetString(StringKeys.RemoveDeviceConfirmationFormat, device.DeviceName),
            LocalizationManager.GetString(StringKeys.RemoveDeviceButton));

        if (!confirmed)
            return;

        try
        {
            await ServiceControlClient.RemoveTrustedDeviceAsync(deviceId);
            await RefreshTrustedDevicesAsync();
        }
        catch (Exception ex)
        {
            ShowLoggedMessage(
                LocalizationManager.GetString(StringKeys.SecurityOperationFailedMessage),
                "Remove trusted device failed",
                ex);
        }
    }

    private void RunElevated(string argument)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = Process.GetCurrentProcess().MainModule!.FileName!,
                Arguments = argument,
                Verb = "runas",
                UseShellExecute = true
            };

            Process.Start(psi);
        }
        catch (Exception ex)
        {
            ShowLoggedMessage(
                LocalizationManager.GetString(StringKeys.AdminRequiredMessage),
                $"Elevated command failed: {argument}",
                ex);
        }
    }

    private async void ShowQr_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureServiceAvailableForSecurityAction())
            return;

        if (_networkDisplayState != NetworkDisplayState.Ready || string.IsNullOrWhiteSpace(_lastExternalIp))
        {
            ShowMessageDialog(LocalizationManager.GetString(StringKeys.ExternalIpUnavailableMessage));
            return;
        }

        try
        {
            var pairingSession = await ServiceControlClient.BeginPairingAsync(5 * 60);

            QrWindowManager.ShowDialog(
                this,
                _lastExternalIp,
                _lastNetworkInfo.IP ?? string.Empty,
                _lastNetworkInfo.MAC ?? string.Empty,
                5055,
                pairingSession);
            await RefreshTrustedDevicesAsync();
        }
        catch (Exception ex)
        {
            ShowLoggedMessage(
                LocalizationManager.GetString(StringKeys.SecurityOperationFailedMessage),
                "Show QR failed",
                ex);
        }
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        LocalizationManager.LanguageChanged -= OnLanguageChanged;
        _statusTimer.Stop();
        QrWindowManager.CloseIfOpen();
        _trayIcon?.Dispose();
    }

    private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        HideToTray();
    }

    private void HideToTray()
    {
        Hide();
    }

    private void OpenGuide_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var fileName = LocalizationManager.GetCurrentLanguage() == AppLanguage.Russian
                ? "index.ru.html"
                : "index.en.html";

            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", fileName);

            if (!File.Exists(path))
                path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "index.en.html");

            Process.Start(new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ShowUnexpectedErrorDialog(ex, "Open guide failed");
        }
    }

    private void OpenLanguageWindow_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var languageWindow = new LanguageWindow
            {
                Owner = this
            };

            languageWindow.ShowDialog();
        }
        catch (Exception ex)
        {
            ShowUnexpectedErrorDialog(ex, "Open language window failed");
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_isExitRequested)
        {
            e.Cancel = true;
            HideToTray();
        }

        base.OnClosing(e);
    }

    public string GetServiceStatusText()
    {
        return CurrentServiceState switch
        {
            ServiceState.Running => LocalizationManager.GetString(StringKeys.ServiceStatusRunning),
            ServiceState.Stopped => LocalizationManager.GetString(StringKeys.ServiceStatusStopped),
            ServiceState.Restarting => LocalizationManager.GetString(StringKeys.ServiceStatusRestarting),
            _ => LocalizationManager.GetString(StringKeys.ServiceStatusNotInstalled)
        };
    }

    private void ShowTrayMenu()
    {
        if (_trayMenu != null)
        {
            _trayMenu.Close();
            return;
        }

        _trayMenu = new TrayMenuWindow(this);

        var handle = new WindowInteropHelper(this).Handle;
        var pos = TrayPositionHelper.GetTrayIconPosition(handle);

        _trayMenu.Left = pos.X - _trayMenu.Width / 2;
        _trayMenu.Top = pos.Y - _trayMenu.Height - 8;
        _trayMenu.Show();
        _trayMenu.Closed += (_, _) => _trayMenu = null;
    }

    public void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    public async void RestartServiceFromTray()
    {
        try
        {
            CurrentServiceState = ServiceState.Restarting;
            _statusTimer.Interval = TimeSpan.FromMilliseconds(500);
            UpdateLocalStatusUI();
            ServiceStatusChanged?.Invoke();

            RunElevated("restart-service");

            await Task.Delay(2000);
            CheckServiceStatus();
        }
        catch (Exception ex)
        {
            LogError("Restart service from tray failed", ex);
        }
    }

    public void ExitApplicationFromTray()
    {
        _isExitRequested = true;
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }

        System.Windows.Application.Current.Shutdown();
    }

    private void UpdateLocalStatusUI()
    {
        if (!IsDispatcherAvailable)
            return;

        Dispatcher.Invoke(() =>
        {
            switch (CurrentServiceState)
            {
                case ServiceState.Running:
                    ServiceStatusText.Text = LocalizationManager.GetString(StringKeys.ServiceStatusRunning);
                    StatusDot.Fill = Brushes.LimeGreen;
                    break;

                case ServiceState.Stopped:
                    ServiceStatusText.Text = LocalizationManager.GetString(StringKeys.ServiceStatusStopped);
                    StatusDot.Fill = Brushes.Red;
                    break;

                case ServiceState.Restarting:
                    ServiceStatusText.Text = LocalizationManager.GetString(StringKeys.ServiceStatusRestarting);
                    StatusDot.Fill = Brushes.Orange;
                    break;

                default:
                    ServiceStatusText.Text = LocalizationManager.GetString(StringKeys.ServiceStatusNotInstalled);
                    StatusDot.Fill = Brushes.Gray;
                    break;
            }

            ShowQrButton.IsEnabled = CanUseSecurityActions;
            ResetPairingsButton.IsEnabled = CanUseSecurityActions;
            TrustedDevicesList.IsEnabled = CanUseSecurityActions;
            TrustedDevicesEmptyText.Text = _trustedDeviceRows.Count == 0
                ? GetTrustedDevicesEmptyStateText()
                : string.Empty;
            UpdateTrustedDevicesScrollHints();
        });
    }

    private bool EnsureServiceAvailableForSecurityAction()
    {
        if (CanUseSecurityActions)
            return true;

        ShowMessageDialog(LocalizationManager.GetString(StringKeys.SecurityServiceUnavailableMessage));
        return false;
    }

    private bool CanUseSecurityActions => CurrentServiceState == ServiceState.Running;

    private bool IsDispatcherAvailable => !Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished;

    private void StartBackgroundTask(Func<Task> action, string operationName)
    {
        _ = RunBackgroundTaskAsync(action, operationName);
    }

    private async Task RunBackgroundTaskAsync(Func<Task> action, string operationName)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            LogError(operationName, ex);
        }
    }

    private void UpdateTrustedDevicesScrollHints()
    {
        if (!IsLoaded || !IsDispatcherAvailable)
            return;

        var canScroll = TrustedDevicesScrollViewer.ScrollableHeight > 0.5;
        TrustedDevicesTopFade.Opacity = canScroll && TrustedDevicesScrollViewer.VerticalOffset > 0.5 ? 1 : 0;
        TrustedDevicesBottomFade.Opacity = canScroll &&
                                           TrustedDevicesScrollViewer.VerticalOffset < TrustedDevicesScrollViewer.ScrollableHeight - 0.5
            ? 1
            : 0;
    }

    private void TrustedDevicesScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        UpdateTrustedDevicesScrollHints();
    }

    private bool ShowConfirmationDialog(string title, string message, string confirmButtonText)
    {
        return PromptDialogWindow.ShowConfirmation(
            this,
            title,
            message,
            confirmButtonText,
            LocalizationManager.GetString(StringKeys.CancelButton));
    }

    private void ShowMessageDialog(string message, string? title = null)
    {
        PromptDialogWindow.ShowMessage(
            this,
            title ?? LocalizationManager.GetString(StringKeys.ProductName),
            message,
            LocalizationManager.GetString(StringKeys.OkButton));
    }

    private void ShowLoggedMessage(string message, string operationName, Exception ex)
    {
        LogError(operationName, ex);
        ShowMessageDialog(message);
    }

    private void ShowUnexpectedErrorDialog(Exception ex, string operationName)
    {
        ShowLoggedMessage(
            LocalizationManager.GetString(StringKeys.UnexpectedUiErrorMessage),
            operationName,
            ex);
    }

    private void LogError(string operationName, Exception ex)
    {
        _logger.LogError($"{operationName}: {ex}");
    }

    private void TrayIcon_MouseUp(object? sender, Forms.MouseEventArgs e)
    {
        if (e.Button == Forms.MouseButtons.Right)
            ShowTrayMenu();
    }

    private sealed class TrustedDeviceRow
    {
        public string DeviceId { get; init; } = string.Empty;
        public string DeviceName { get; init; } = string.Empty;
        public string CreatedAtText { get; init; } = string.Empty;
        public string LastSeenText { get; init; } = string.Empty;
        public string RemoveButtonText { get; init; } = string.Empty;
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        if (!IsDispatcherAvailable)
            return;

        Dispatcher.BeginInvoke(ApplyLocalization);
    }
}
