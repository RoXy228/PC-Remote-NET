using PCRemote.Core.Networking;
using PCRemote.Core.Security;
using QRCoder;
using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using PCRemote.Core.Logging;
using PCRemote.Core.Models;
using PCRemote.Core.Localization;
using PCRemote.WPF.IPC;
using System.Windows.Threading;

namespace PCRemote.WPF
{
    public partial class QrWindow : Window
    {
        private readonly FileLogger _logger = new();
        private PairingSessionInfo? _pairingSession;
        private readonly DispatcherTimer _countdownTimer = new();
        private bool _isClosing;
        private bool _pairingClosed;

        public QrWindow(string ip, int port)
        {
            var networkInfo = NetworkUtils.GetNetworkInfo();
            InitializeQrWindow(ip, networkInfo.IP, networkInfo.MAC, port, null);
        }

        public QrWindow(string externalIp, string localIp, IReadOnlyList<string> localIps, string mac, int port, PairingSessionInfo pairingSession)
        {
            InitializeQrWindow(externalIp, localIp, localIps, mac, port, pairingSession);
        }

        private void InitializeQrWindow(string externalIp, string localIp, string mac, int port, PairingSessionInfo? pairingSession)
        {
            InitializeQrWindow(
                externalIp,
                localIp,
                string.IsNullOrWhiteSpace(localIp) ? Array.Empty<string>() : new[] { localIp },
                mac,
                port,
                pairingSession);
        }

        private void InitializeQrWindow(
            string externalIp,
            string localIp,
            IReadOnlyList<string> localIps,
            string mac,
            int port,
            PairingSessionInfo? pairingSession)
        {
            InitializeComponent();
            _pairingSession = pairingSession;
            LocalizationManager.LanguageChanged += OnLanguageChanged;
            ApplyLocalization();
            GenerateQr(externalIp, localIp, localIps, mac, port, pairingSession);
            InitializeCountdown();
            Loaded += QrWindow_Loaded;
        }

        private void ApplyLocalization()
        {
            Title = LocalizationManager.GetString(StringKeys.ScanQrTitle);
            QrTitleText.Text = LocalizationManager.GetString(StringKeys.ScanQrTitle);
            QrHintText.Text = LocalizationManager.GetString(StringKeys.PairingWindowNotice);
            CancelButtonControl.Content = LocalizationManager.GetString(StringKeys.CancelButton);
        }

        private void InitializeCountdown()
        {
            if (_pairingSession == null)
            {
                PairingStatusText.Text = string.Empty;
                return;
            }

            _countdownTimer.Interval = TimeSpan.FromSeconds(1);
            _countdownTimer.Tick += (_, _) => UpdateCountdown();
            UpdateCountdown();
            _countdownTimer.Start();
        }

        private void UpdateCountdown()
        {
            if (_pairingSession == null)
                return;

            var remaining = _pairingSession.ExpiresAtUtc - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                PairingStatusText.Text = LocalizationManager.GetString(StringKeys.PairingNotActiveError);
                _countdownTimer.Stop();
                return;
            }

            PairingStatusText.Text = LocalizationManager.GetString(
                StringKeys.PairingTimeRemainingFormat,
                remaining.ToString(@"m\:ss"));
        }

        private void GenerateQr(
            string externalIp,
            string localIp,
            IReadOnlyList<string> localIps,
            string mac,
            int port,
            PairingSessionInfo? pairingSession)
        {
            try
            {
                var key = pairingSession?.PairingKeyBase64 ?? KeyManager.GetKeyBase64();

                var payload = new
                {
                    external_ip = externalIp,
                    local_ip = localIp,
                    local_ips = localIps,
                    port = port,
                    pairing_key = key,
                    key = key,
                    tls_fingerprint = pairingSession?.TlsFingerprint ?? string.Empty,
                    mac = mac
                };

                string json = JsonSerializer.Serialize(payload);

                using var generator = new QRCodeGenerator();
                var data = generator.CreateQrCode(json, QRCodeGenerator.ECCLevel.H);
                var qr = new PngByteQRCode(data);

                byte[] darkColor = { 46, 123, 214, 255 };
                byte[] lightColor = { 0, 0, 0, 0 };

                byte[] bytes = qr.GetGraphic(
                     28,
                     darkColor,
                     lightColor,
                     true
                );
                using var ms = new MemoryStream(bytes);

                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = ms;
                image.EndInit();

                QrImage.Source = image;
            }
            catch (Exception ex)
            {
                _logger.LogError($"QR generation failed: {ex}");
                throw;
            }
        }
        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            CloseWithAnimation();
        }
        private void QrWindow_Loaded(object sender, RoutedEventArgs e)
        {
            Focus(); 

            if (Owner != null)
                Owner.Effect = new BlurEffect { Radius = 10 };

            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180));
            BeginAnimation(Window.OpacityProperty, fade);
        }
        private void CloseWithAnimation()
        {
            if (_isClosing)
                return;

            _isClosing = true;

            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150));
            fade.Completed += (s, e) =>
            {
                if (Owner != null)
                    Owner.Effect = null;

                Close();
            };

            BeginAnimation(Window.OpacityProperty, fade);
        }
        private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
                CloseWithAnimation();
        }

        protected override void OnClosed(EventArgs e)
        {
            _countdownTimer.Stop();
            LocalizationManager.LanguageChanged -= OnLanguageChanged;

            if (_pairingSession != null && !_pairingClosed)
            {
                _pairingClosed = true;
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await ServiceControlClient.EndPairingAsync();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError($"End pairing failed on QR window close: {ex}");
                    }
                });
            }

            if (Owner != null)
                Owner.Effect = null;

            base.OnClosed(e);
        }

        private void OnLanguageChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(ApplyLocalization);
        }
    }
}
