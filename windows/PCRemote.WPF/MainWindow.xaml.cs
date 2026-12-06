using Microsoft.VisualBasic.Devices;
using Microsoft.Win32;
using PCRemote.Core.Networking;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.ServiceProcess;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Brushes = System.Windows.Media.Brushes;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using PCRemote.Core.Logging;
using PCRemote.Core.Localization;
using PCRemote.WPF.Services;
using PCRemote.WPF.IPC;
using PCRemote.Core.Security;
using PCRemote.Core.Models;


namespace PCRemote.WPF
{
    public partial class MainWindow : Window
    {
        public event Action? ServiceStatusChanged;
        private readonly FileLogger _logger = new();
        private DispatcherTimer _statusTimer = new();
        private Forms.NotifyIcon? _trayIcon;
        private bool _isExitRequested = false;
        private TrayMenuWindow? _trayMenu;
        private bool _networkReady = false;
        private bool _isRefreshingNetwork;
        private bool _isServiceActionInProgress;
        private IReadOnlyList<TrustedDeviceInfo> _trustedDevices = [];
        private NetworkInfo? _currentNetworkInfo;
        private IpFullInfo? _currentExternalInfo;
        private const int PairingWindowDurationSeconds = 300;
        private static readonly HttpClient _http = new()
        {
            Timeout = TimeSpan.FromSeconds(3)
        };

        public MainWindow()
        {
            InitializeComponent();
            InitializeTray();
            ApplyLocalization();
            LocalizationManager.LanguageChanged += OnLanguageChanged;
        }
        private void InitializeTray()
        {
            _trayIcon = new Forms.NotifyIcon();
            _trayIcon.Text = LocalizationManager.GetString(StringKeys.ProductName);

            var stream = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/icon.ico"));

            _trayIcon.Icon = new System.Drawing.Icon(stream.Stream);

            _trayIcon.Visible = true;
            _trayIcon.MouseUp += TrayIcon_MouseUp;
        }
        private void TrayIcon_MouseUp(object? sender, Forms.MouseEventArgs e)
        {
            if (e.Button == Forms.MouseButtons.Right)
            {
                ShowTrayMenu();
            }
        }
        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            CheckServiceStatus();
            _ = RefreshAllNetworkWithRetryAsync();
            _ = RefreshTrustedDevicesAsync();

            _statusTimer.Interval = TimeSpan.FromSeconds(3);
            _statusTimer.Tick += async (s, e) =>
            {
                CheckServiceStatus();

                var net = NetworkUtils.GetNetworkInfo();

                bool hasLocal = !string.IsNullOrWhiteSpace(net.IP) && net.IP != "0.0.0.0";

                if (!hasLocal || !_networkReady)
                    await RefreshAllNetworkWithRetryAsync();
            };

            _statusTimer.Start();

            if (App.IsAutoStart)
            {
                Hide();
            }
        }

        private void CheckServiceStatus()
        {
            if (!_isServiceActionInProgress)
            {
                var snapshot = ServiceLifecycleManager.GetSnapshot();
                CurrentServiceState = snapshot.State;
            }

            UpdateLocalStatusUI();
            ServiceStatusChanged?.Invoke();

            if (_isServiceActionInProgress)
                _statusTimer.Interval = TimeSpan.FromMilliseconds(500);
            else
                _statusTimer.Interval = TimeSpan.FromSeconds(2);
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

                    // ipinfo
                    if (url.Contains("ipinfo"))
                    {
                        var doc = JsonDocument.Parse(json);
                        return new IpFullInfo
                        {
                            query = doc.RootElement.GetProperty("ip").GetString(),
                            countryCode = doc.RootElement.GetProperty("country").GetString()
                        };
                    }

                    // ipify
                    if (url.Contains("ipify"))
                    {
                        var doc = JsonDocument.Parse(json);
                        return new IpFullInfo
                        {
                            query = doc.RootElement.GetProperty("ip").GetString(),
                            countryCode = "--"
                        };
                    }

                    if (url.Contains("ipapi.co"))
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
                    // пробуем следующий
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

            try
            {
                RenderNetworkPlaceholder(waiting: true);

                for (int i = 0; i < 30; i++)
                {
                    var data = await GetExternalInfoAsync();
                    var net = NetworkUtils.GetNetworkInfo();

                    bool hasLocal = !string.IsNullOrWhiteSpace(net.IP) && net.IP != "0.0.0.0";
                    var externalIp = data?.query;
                    bool hasExternal = !string.IsNullOrWhiteSpace(externalIp);

                    if (hasLocal && hasExternal)
                    {
                        RenderNetworkData(net, data!);
                        return;
                    }

                    await Task.Delay(1000);
                }

                RenderNetworkPlaceholder(waiting: false);
            }
            finally
            {
                _isRefreshingNetwork = false;
            }
        }

        private void RenderNetworkData(NetworkInfo net, IpFullInfo externalInfo)
        {
            _currentNetworkInfo = net;
            _currentExternalInfo = externalInfo;
            _networkReady = true;

            var externalIp = externalInfo.query ?? string.Empty;
            var country = externalInfo.countryCode ?? "--";

            IpValue.Text = externalIp;
            CountryCode.Text = country;
            IpValue.Foreground = GetIpColor(externalIp, net.IP ?? "");

            IpTextlocal.Text = LocalizationManager.GetString(StringKeys.LocalIpLabelFormat, net.IP ?? "0.0.0.0");
            MAC.Text = LocalizationManager.GetString(StringKeys.MacAddressLabelFormat, net.MAC);
            PortText.Text = LocalizationManager.GetString(StringKeys.PortLabelFormat, 5055);
            InterfaceTypeText.Text = LocalizationManager.GetString(StringKeys.InterfaceLabelFormat, net.Type);
        }

        private void RenderNetworkPlaceholder(bool waiting)
        {
            _currentNetworkInfo = NetworkUtils.GetNetworkInfo();
            _currentExternalInfo = null;

            var net = _currentNetworkInfo;

            CountryCode.Text = "";
            IpTextlocal.Text = LocalizationManager.GetString(StringKeys.LocalIpLabelFormat, net.IP ?? "0.0.0.0");
            MAC.Text = LocalizationManager.GetString(StringKeys.MacAddressLabelFormat, net.MAC);
            PortText.Text = LocalizationManager.GetString(StringKeys.PortLabelFormat, 5055);
            InterfaceTypeText.Text = LocalizationManager.GetString(StringKeys.InterfaceLabelFormat, net.Type);

            IpValue.Text = waiting
                ? LocalizationManager.GetString(StringKeys.WaitingForNetwork)
                : LocalizationManager.GetString(StringKeys.NoNetwork);
            IpValue.Foreground = waiting ? Brushes.Gray : Brushes.Red;
        }

        private bool IsBadIp(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip))
                return true;

            var parts = ip.Split('.');
            if (parts.Length != 4) return true;

            if (!int.TryParse(parts[0], out int a) ||
                !int.TryParse(parts[1], out int b))
                return true;

            return
                // Private
                a == 10 ||
                (a == 172 && b >= 16 && b <= 31) ||

                // CGNAT
                (a == 100 && b >= 64 && b <= 127) ||

                // Link-local
                (a == 169 && b == 254) ||

                // Loopback
                a == 127 ||

                // Reserved / мусор
                a == 0 ||
                a >= 224 ||

                // тестовые диапазоны
                (a == 198 && (b == 18 || b == 19)) ||
                (a == 192 && b == 0);
        }

        private System.Windows.Media.Brush GetIpColor(string externalIp, string localIp)
        {
            if (IsBadIp(externalIp))
                return Brushes.Red;

            if (localIp.StartsWith("10."))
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
                _logger.LogError($"Network refresh failed: {ex}");
                ShowAppMessage(LocalizationManager.GetString(StringKeys.NetworkRefreshFailedMessage));
            }
        }

        private async void RestartService_Click(object sender, RoutedEventArgs e)
        {
            await ExecutePrimaryServiceActionAsync();
        }

        private async void StopService_Click(object sender, RoutedEventArgs e)
        {
            var before = ServiceLifecycleManager.GetSnapshot();

            if (before.State != ServiceLifecycleState.Running)
            {
                CheckServiceStatus();
                return;
            }

            try
            {
                _logger.Log(
                    $"Stop service UI command scheduled. State={before.State}; Status={before.Status}; StartType={before.StartType}.");

                await RunElevatedAsync("stop-service");
                await Task.Delay(300);

                CheckServiceStatus();

                var after = ServiceLifecycleManager.GetSnapshot();
                if (after.State == ServiceLifecycleState.Running)
                {
                    _logger.LogError(
                        $"Stop service finished unexpectedly. Final state={after.State}; Status={after.Status}; StartType={after.StartType}.");
                    ShowAppMessage(LocalizationManager.GetString(StringKeys.ServiceStopFailedMessage));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Stop service failed: {ex}");
                ShowAppMessage(LocalizationManager.GetString(StringKeys.ServiceStopFailedMessage));
                CheckServiceStatus();
            }
        }

        private async Task ExecutePrimaryServiceActionAsync()
        {
            var before = ServiceLifecycleManager.GetSnapshot();

            if (!before.IsInstalled)
            {
                CurrentServiceState = ServiceLifecycleState.Unknown;
                UpdateLocalStatusUI();
                ServiceStatusChanged?.Invoke();
                ShowAppInfo(LocalizationManager.GetString(StringKeys.ServiceNotInstalledActionMessage));
                return;
            }

            var actionText = GetPrimaryServiceActionText(before.State);
            _logger.Log(
                $"Primary service UI command scheduled. ActionText={actionText}; State={before.State}; Status={before.Status}; StartType={before.StartType}.");

            _isServiceActionInProgress = true;
            CurrentServiceState = before.State == ServiceLifecycleState.Running
                ? ServiceLifecycleState.Restarting
                : ServiceLifecycleState.Starting;
            UpdateLocalStatusUI();
            ServiceStatusChanged?.Invoke();

            var commandCompleted = false;

            try
            {
                await RunElevatedAsync("restart-service");
                commandCompleted = true;
                await Task.Delay(300);
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                _logger.LogError($"Primary service action canceled by user: {ex}");
                ShowAppWarning(LocalizationManager.GetString(StringKeys.AdminRequiredMessage));
                return;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Primary service action failed before verification: {ex}");
            }
            finally
            {
                _isServiceActionInProgress = false;
            }

            CheckServiceStatus();

            var after = ServiceLifecycleManager.GetSnapshot();
            if (!commandCompleted)
            {
                var failureKey = before.State == ServiceLifecycleState.Running
                    ? StringKeys.ServiceRestartFailedMessage
                    : StringKeys.ServiceStartFailedMessage;
                ShowAppMessage(LocalizationManager.GetString(failureKey));
                return;
            }

            if (after.State != ServiceLifecycleState.Running)
            {
                _logger.LogError(
                    $"Primary service action failed. Before={before.State}/{before.Status}/{before.StartType}; After={after.State}/{after.Status}/{after.StartType}.");

                if (after.State == ServiceLifecycleState.Disabled)
                {
                    ShowAppMessage(LocalizationManager.GetString(StringKeys.ServiceDisabledActionFailedMessage));
                    return;
                }

                var failureKey = before.State == ServiceLifecycleState.Running
                    ? StringKeys.ServiceRestartFailedMessage
                    : StringKeys.ServiceStartFailedMessage;

                ShowAppMessage(LocalizationManager.GetString(failureKey));
            }
        }

        private async Task RunElevatedAsync(string argument)
        {
            var psi = new ProcessStartInfo
            {
                FileName = Process.GetCurrentProcess().MainModule!.FileName!,
                Arguments = argument,
                Verb = "runas",
                UseShellExecute = true
            };

            using var process = Process.Start(psi)
                ?? throw new InvalidOperationException("Failed to start elevated process.");

            await process.WaitForExitAsync();

            if (process.ExitCode != 0)
                throw new InvalidOperationException($"Elevated process failed with exit code {process.ExitCode}.");
        }
        private async void ShowQr_Click(object sender, RoutedEventArgs e)
        {
            if (!IsSecurityServiceAvailable())
            {
                ShowAppWarning(LocalizationManager.GetString(StringKeys.SecurityServiceUnavailableMessage));
                return;
            }

            try
            {
                string ip = IpValue.Text;

                if (string.IsNullOrWhiteSpace(ip)
                    || ip == LocalizationManager.GetString(StringKeys.ExternalIpUnavailableState)
                    || ip == LocalizationManager.GetString(StringKeys.WaitingForNetwork)
                    || ip == LocalizationManager.GetString(StringKeys.NoNetwork))
                {
                    ShowAppInfo(LocalizationManager.GetString(StringKeys.ExternalIpUnavailableMessage));
                    return;
                }

                var net = NetworkUtils.GetNetworkInfo();
                var pairingSession = await ServiceControlClient.BeginPairingAsync(PairingWindowDurationSeconds);

                try
                {
                    QrWindowManager.ShowDialog(this, ip, net.IP, net.LocalIps, net.MAC, 5055, pairingSession);
                }
                finally
                {
                    try
                    {
                        await ServiceControlClient.EndPairingAsync();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError($"End pairing failed after QR window close: {ex}");
                    }
                }

                await RefreshTrustedDevicesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError($"Show QR failed: {ex}");
                ShowAppMessage(LocalizationManager.GetString(StringKeys.SecurityOperationFailedMessage));
            }
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            _statusTimer.Stop();
            LocalizationManager.LanguageChanged -= OnLanguageChanged;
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
                var assetsDirectory = System.IO.Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "Assets");

                var preferredFile = LocalizationManager.GetCurrentLanguage() == AppLanguage.Russian
                    ? "index.ru.html"
                    : "index.en.html";

                var fallbackFile = preferredFile == "index.ru.html"
                    ? "index.en.html"
                    : "index.ru.html";

                var preferredPath = System.IO.Path.Combine(assetsDirectory, preferredFile);
                var fallbackPath = System.IO.Path.Combine(assetsDirectory, fallbackFile);

                var path = File.Exists(preferredPath)
                    ? preferredPath
                    : fallbackPath;

                if (!File.Exists(path))
                    throw new FileNotFoundException("Guide HTML file was not found.", preferredPath);

                Process.Start(new ProcessStartInfo
                {
                    FileName = path,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"Open guide failed: {ex}");
                ShowAppMessage(LocalizationManager.GetString(StringKeys.GuideOpenFailedMessage));
            }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!_isExitRequested)
            {
                e.Cancel = true;
                HideToTray();
            }

            base.OnClosing(e);
        }

        private void OpenLanguageWindow_Click(object sender, RoutedEventArgs e)
        {
            var languageWindow = new LanguageWindow
            {
                Owner = this
            };

            languageWindow.ShowDialog();
        }

        private async void ResetPairings_Click(object sender, RoutedEventArgs e)
        {
            if (!IsSecurityServiceAvailable())
            {
                ShowAppWarning(LocalizationManager.GetString(StringKeys.SecurityServiceUnavailableMessage));
                return;
            }

            var confirmation = ShowAppConfirmation(
                LocalizationManager.GetString(StringKeys.ResetPairingsConfirmation),
                LocalizationManager.GetString(StringKeys.OkButton));

            if (!confirmation)
                return;

            try
            {
                await ServiceControlClient.ResetSecurityAsync();
                await RefreshTrustedDevicesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError($"Reset pairings failed: {ex}");
                ShowAppMessage(LocalizationManager.GetString(StringKeys.SecurityOperationFailedMessage));
            }
        }

        internal async Task RefreshTrustedDevicesAsync()
        {
            if (!IsSecurityServiceAvailable())
            {
                _trustedDevices = [];
                BindTrustedDevices();
                return;
            }

            try
            {
                _trustedDevices = (await ServiceControlClient.GetTrustedDevicesAsync())
                    .OrderByDescending(device => device.LastSeenAtUtc)
                    .ThenBy(device => device.DeviceName, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();

                BindTrustedDevices();
            }
            catch (Exception ex)
            {
                _logger.LogError($"Refresh trusted devices failed: {ex}");
                _trustedDevices = [];
                BindTrustedDevices();
            }
        }

        private void BindTrustedDevices()
        {
            Dispatcher.Invoke(() =>
            {
                var items = _trustedDevices
                    .Select(device => new TrustedDeviceListItem(
                        device.DeviceId,
                        device.DeviceName,
                        FormatUtc(device.CreatedAtUtc),
                        FormatUtc(device.LastSeenAtUtc),
                        LocalizationManager.GetString(StringKeys.RemoveDeviceButton)))
                    .ToList();

                TrustedDevicesList.ItemsSource = items;
                TrustedDevicesEmptyText.Text = LocalizationManager.GetString(StringKeys.TrustedDevicesEmptyState);
                TrustedDevicesEmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                TrustedDevicesList.Visibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            });
        }

        private static string FormatUtc(DateTime value)
        {
            if (value == default)
                return "—";

            return value.ToLocalTime().ToString("g");
        }

        private async void RemoveTrustedDevice_Click(object sender, RoutedEventArgs e)
        {
            if (!IsSecurityServiceAvailable())
            {
                ShowAppWarning(LocalizationManager.GetString(StringKeys.SecurityServiceUnavailableMessage));
                return;
            }

            if (sender is not System.Windows.Controls.Button button || button.Tag is not string deviceId)
                return;

            var deviceName = (button.DataContext as TrustedDeviceListItem)?.DeviceName ?? deviceId;
            var confirmation = ShowAppConfirmation(
                LocalizationManager.GetString(StringKeys.RemoveDeviceConfirmationFormat, deviceName),
                LocalizationManager.GetString(StringKeys.RemoveDeviceButton));

            if (!confirmation)
                return;

            try
            {
                await ServiceControlClient.RemoveTrustedDeviceAsync(deviceId);
                await RefreshTrustedDevicesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError($"Remove trusted device failed for {deviceId}: {ex}");
                ShowAppMessage(LocalizationManager.GetString(StringKeys.SecurityOperationFailedMessage));
            }
        }

        private bool IsSecurityServiceAvailable()
        {
            return ServiceLifecycleManager.GetSnapshot().State == ServiceLifecycleState.Running;
        }

        private void ApplyLocalization()
        {
            Title = LocalizationManager.GetString(StringKeys.ProductName);
            WindowTitleText.Text = LocalizationManager.GetString(StringKeys.ProductName);
            LanguageButton.ToolTip = LocalizationManager.GetString(StringKeys.LanguageButtonToolTip);
            GuideButton.ToolTip = LocalizationManager.GetString(StringKeys.GuideButtonToolTip);
            if (_trayIcon != null)
                _trayIcon.Text = LocalizationManager.GetString(StringKeys.ProductName);

            ServiceStatusSectionTitleText.Text = LocalizationManager.GetString(StringKeys.ServiceStatusSectionTitle);
            NetworkSectionTitleText.Text = LocalizationManager.GetString(StringKeys.NetworkSectionTitle);
            SecuritySectionTitleText.Text = LocalizationManager.GetString(StringKeys.SecuritySectionTitle);
            ExternalIpLabelRun.Text = LocalizationManager.GetString(StringKeys.ExternalIpLabel);
            RefreshNetworkActionText.Text = LocalizationManager.GetString(StringKeys.RefreshAction);
            ShowQrButton.Content = LocalizationManager.GetString(StringKeys.ShowQrButton);
            ResetPairingsButton.Content = LocalizationManager.GetString(StringKeys.ResetPairingsButton);
            PairingWindowNoticeText.Text = LocalizationManager.GetString(StringKeys.PairingWindowNotice);
            TrustedDevicesSectionTitleText.Text = LocalizationManager.GetString(StringKeys.TrustedDevicesSectionTitle);
            DeviceNameHeaderText.Text = LocalizationManager.GetString(StringKeys.DeviceNameColumnHeader);
            FirstPairedHeaderText.Text = LocalizationManager.GetString(StringKeys.FirstPairedColumnHeader);
            LastAccessHeaderText.Text = LocalizationManager.GetString(StringKeys.LastAccessColumnHeader);

            RefreshNetworkSectionLocalization();
            UpdateLocalStatusUI();
            BindTrustedDevices();
        }

        private void RefreshNetworkSectionLocalization()
        {
            if (_isRefreshingNetwork && _currentNetworkInfo == null)
            {
                RenderNetworkPlaceholder(waiting: true);
                return;
            }

            var net = _currentNetworkInfo ?? NetworkUtils.GetNetworkInfo();

            if (_networkReady && _currentExternalInfo is not null && !string.IsNullOrWhiteSpace(_currentExternalInfo.query))
            {
                RenderNetworkData(net, _currentExternalInfo);
                return;
            }

            RenderNetworkPlaceholder(waiting: _isRefreshingNetwork);
        }

        private void OnLanguageChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(ApplyLocalization);
        }

        public string GetServiceStatusText()
        {
            return GetServiceStatusText(CurrentServiceState);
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

            _trayMenu.Closed += (s, e) => _trayMenu = null;
        }
        public void ShowFromTray()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }
        public async void RestartServiceFromTray()
        {
            await ExecutePrimaryServiceActionAsync();
        }
        public void ExitApplicationFromTray()
        {
            _isExitRequested = true;
            _trayIcon!.Visible = false;
            _trayIcon.Dispose();
            System.Windows.Application.Current.Shutdown();
        }
        internal ServiceLifecycleState CurrentServiceState { get; private set; }

        public string GetPrimaryServiceActionText()
        {
            return GetPrimaryServiceActionText(CurrentServiceState);
        }

        public bool CanExecutePrimaryServiceAction()
        {
            return CurrentServiceState is not ServiceLifecycleState.Unknown
                and not ServiceLifecycleState.Starting
                and not ServiceLifecycleState.Restarting;
        }

        public bool CanStopService()
        {
            return CurrentServiceState == ServiceLifecycleState.Running;
        }

        private void UpdateLocalStatusUI()
        {
            Dispatcher.Invoke(() =>
            {
                switch (CurrentServiceState)
                {
                    case ServiceLifecycleState.Running:
                        ServiceStatusText.Text = GetServiceStatusText(CurrentServiceState);
                        StatusDot.Fill = Brushes.LimeGreen;
                        break;

                    case ServiceLifecycleState.Stopped:
                        ServiceStatusText.Text = GetServiceStatusText(CurrentServiceState);
                        StatusDot.Fill = Brushes.Red;
                        break;

                    case ServiceLifecycleState.Disabled:
                        ServiceStatusText.Text = GetServiceStatusText(CurrentServiceState);
                        StatusDot.Fill = Brushes.OrangeRed;
                        break;

                    case ServiceLifecycleState.Starting:
                    case ServiceLifecycleState.Restarting:
                        ServiceStatusText.Text = GetServiceStatusText(CurrentServiceState);
                        StatusDot.Fill = Brushes.Orange;
                        break;

                    default:
                        ServiceStatusText.Text = GetServiceStatusText(CurrentServiceState);
                        StatusDot.Fill = Brushes.Gray;
                        break;
                }

                RestartServiceButton.Content = GetPrimaryServiceActionText(CurrentServiceState);
                RestartServiceButton.IsEnabled = CanExecutePrimaryServiceAction();
                StopServiceButton.Content = LocalizationManager.GetString(StringKeys.StopButton);
                StopServiceButton.IsEnabled = CanStopService();
            });
        }

        private string GetServiceStatusText(ServiceLifecycleState state)
        {
            return state switch
            {
                ServiceLifecycleState.Running => LocalizationManager.GetString(StringKeys.ServiceStatusRunning),
                ServiceLifecycleState.Stopped => LocalizationManager.GetString(StringKeys.ServiceStatusStopped),
                ServiceLifecycleState.Disabled => LocalizationManager.GetString(StringKeys.ServiceStatusDisabled),
                ServiceLifecycleState.Starting => LocalizationManager.GetString(StringKeys.ServiceStatusStarting),
                ServiceLifecycleState.Restarting => LocalizationManager.GetString(StringKeys.ServiceStatusRestarting),
                _ => LocalizationManager.GetString(StringKeys.ServiceStatusNotInstalled)
            };
        }

        private string GetPrimaryServiceActionText(ServiceLifecycleState state)
        {
            return state == ServiceLifecycleState.Running || state == ServiceLifecycleState.Restarting
                ? LocalizationManager.GetString(StringKeys.RestartButton)
                : LocalizationManager.GetString(StringKeys.StartButton);
        }

        private void ShowAppMessage(string message)
        {
            PromptDialogWindow.ShowMessage(
                this,
                LocalizationManager.GetString(StringKeys.ProductName),
                message,
                LocalizationManager.GetString(StringKeys.OkButton),
                PromptDialogKind.Error);
        }

        private void ShowAppInfo(string message)
        {
            PromptDialogWindow.ShowMessage(
                this,
                LocalizationManager.GetString(StringKeys.ProductName),
                message,
                LocalizationManager.GetString(StringKeys.OkButton),
                PromptDialogKind.Info);
        }

        private void ShowAppWarning(string message)
        {
            PromptDialogWindow.ShowMessage(
                this,
                LocalizationManager.GetString(StringKeys.ProductName),
                message,
                LocalizationManager.GetString(StringKeys.OkButton),
                PromptDialogKind.Warning);
        }

        private bool ShowAppConfirmation(string message, string primaryButtonText)
        {
            return PromptDialogWindow.ShowConfirmation(
                this,
                LocalizationManager.GetString(StringKeys.ProductName),
                message,
                primaryButtonText,
                LocalizationManager.GetString(StringKeys.CancelButton),
                PromptDialogKind.Warning);
        }

        private sealed record TrustedDeviceListItem(
            string DeviceId,
            string DeviceName,
            string CreatedAtText,
            string LastSeenText,
            string RemoveButtonText);
    }
}
