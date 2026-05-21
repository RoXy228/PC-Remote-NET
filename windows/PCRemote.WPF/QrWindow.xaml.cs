using PCRemote.Core.Localization;
using PCRemote.Core.Models;
using PCRemote.WPF.IPC;
using QRCoder;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PCRemote.WPF;

public partial class QrWindow : Window
{
    private readonly DateTime _expiresAtUtc;
    private readonly DispatcherTimer _countdownTimer = new();
    private bool _isClosing;

    public QrWindow(
        string externalIp,
        string localIp,
        string mac,
        int port,
        PairingSessionInfo pairingSession)
    {
        InitializeComponent();

        _expiresAtUtc = pairingSession.ExpiresAtUtc;
        GenerateQr(externalIp, localIp, mac, port, pairingSession);
        ApplyLocalization();

        LocalizationManager.LanguageChanged += OnLanguageChanged;
        Loaded += QrWindow_Loaded;

        _countdownTimer.Interval = TimeSpan.FromSeconds(1);
        _countdownTimer.Tick += (_, _) => UpdatePairingTimeRemaining();
    }

    private void ApplyLocalization()
    {
        Title = LocalizationManager.GetString(StringKeys.ProductName);
        QrTitleText.Text = LocalizationManager.GetString(StringKeys.ScanQrTitle);
        QrHintText.Text = LocalizationManager.GetString(StringKeys.PairingWindowNotice);
        CancelButtonControl.Content = LocalizationManager.GetString(StringKeys.CancelButton);
        UpdatePairingTimeRemaining();
    }

    private void GenerateQr(
        string externalIp,
        string localIp,
        string mac,
        int port,
        PairingSessionInfo pairingSession)
    {
        var payload = new
        {
            external_ip = externalIp,
            local_ip = localIp,
            port,
            pairing_key = pairingSession.PairingKeyBase64,
            tls_fingerprint = pairingSession.TlsFingerprint,
            mac
        };

        var json = JsonSerializer.Serialize(payload);

        using var generator = new QRCodeGenerator();
        var data = generator.CreateQrCode(json, QRCodeGenerator.ECCLevel.H);
        var qr = new PngByteQRCode(data);

        byte[] darkColor = { 46, 123, 214, 255 };
        byte[] lightColor = { 0, 0, 0, 0 };

        var bytes = qr.GetGraphic(28, darkColor, lightColor, true);
        using var ms = new MemoryStream(bytes);

        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = ms;
        image.EndInit();

        QrImage.Source = image;
    }

    private void UpdatePairingTimeRemaining()
    {
        var remaining = _expiresAtUtc - DateTime.UtcNow;
        if (remaining <= TimeSpan.Zero)
        {
            PairingStatusText.Text = LocalizationManager.GetString(
                StringKeys.PairingTimeRemainingFormat,
                "00:00");
            CloseWithAnimation();
            return;
        }

        PairingStatusText.Text = LocalizationManager.GetString(
            StringKeys.PairingTimeRemainingFormat,
            remaining.ToString(@"mm\:ss"));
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

        _countdownTimer.Start();

        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180));
        BeginAnimation(Window.OpacityProperty, fade);
    }

    private void CloseWithAnimation()
    {
        if (_isClosing)
            return;

        _isClosing = true;

        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150));
        fade.Completed += (_, _) =>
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
        if (Owner != null)
            Owner.Effect = null;

        LocalizationManager.LanguageChanged -= OnLanguageChanged;
        _ = EndPairingSafelyAsync();
        base.OnClosed(e);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Dispatcher.Invoke(ApplyLocalization);
    }

    private static async Task EndPairingSafelyAsync()
    {
        try
        {
            await ServiceControlClient.EndPairingAsync();
        }
        catch
        {
        }
    }
}
