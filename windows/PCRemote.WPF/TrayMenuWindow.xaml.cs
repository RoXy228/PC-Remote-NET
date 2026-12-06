using PCRemote.Core.Localization;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace PCRemote.WPF;

public partial class TrayMenuWindow : Window
{
    private readonly MainWindow _main;

    public TrayMenuWindow(MainWindow main)
    {
        InitializeComponent();
        _main = main;

        _main.ServiceStatusChanged += UpdateStatus;
        LocalizationManager.LanguageChanged += OnLanguageChanged;

        ApplyLocalization();
        UpdateStatus();
    }

    private void ApplyLocalization()
    {
        ProductNameText.Text = LocalizationManager.GetString(StringKeys.ProductName);
        OpenButton.Content = LocalizationManager.GetString(StringKeys.TrayOpenButton);
        ExitButton.Content = LocalizationManager.GetString(StringKeys.TrayExitButton);
        UpdateStatus();
    }

    public void UpdateStatus()
    {
        Dispatcher.Invoke(() =>
        {
            ServiceStatusText.Text = LocalizationManager.GetString(
                StringKeys.TrayServiceStatusFormat,
                _main.GetServiceStatusText());

            RestartButton.Content = _main.GetPrimaryServiceActionText();
            RestartButton.IsEnabled = _main.CanExecutePrimaryServiceAction();
        });
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        _main.ShowFromTray();
        Close();
    }

    private async void Restart_Click(object sender, RoutedEventArgs e)
    {
        ServiceStatusText.Text = LocalizationManager.GetString(
            StringKeys.TrayServiceStatusFormat,
            _main.GetServiceStatusText());

        _main.RestartServiceFromTray();
        await Task.Delay(1500);
        UpdateStatus();
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        _main.ExitApplicationFromTray();
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);

        PreparePosition();
        Activate();
        Focus();

        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140));
        var scale = new DoubleAnimation(0.95, 1, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new QuadraticEase()
        };
        var slide = new DoubleAnimation(20, 0, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new QuadraticEase()
        };

        BeginAnimation(OpacityProperty, fade);
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, scale);
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, scale);
        CardSlide.BeginAnimation(TranslateTransform.YProperty, slide);
    }

    public void PreparePosition()
    {
        UpdateLayout();
        Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        Arrange(new Rect(0, 0, DesiredSize.Width, DesiredSize.Height));

        var trayPoint = new System.Windows.Point(0, 0);
        var haveTray = false;

        try
        {
            var mainHandle = new System.Windows.Interop.WindowInteropHelper(_main).Handle;
            trayPoint = TrayPositionHelper.GetTrayIconPosition(mainHandle);
            if (trayPoint.X != 0 || trayPoint.Y != 0)
                haveTray = true;
        }
        catch
        {
            haveTray = false;
        }

        if (!haveTray)
        {
            var mouse = System.Windows.Forms.Control.MousePosition;
            trayPoint = new System.Windows.Point(mouse.X, mouse.Y);
        }

        var source = PresentationSource.FromVisual(_main) ?? PresentationSource.FromVisual(this);
        var transformFromDevice = Matrix.Identity;
        if (source?.CompositionTarget != null)
            transformFromDevice = source.CompositionTarget.TransformFromDevice;

        var dipPoint = transformFromDevice.Transform(trayPoint);

        Debug.WriteLine($"trayPoint(device)={trayPoint.X},{trayPoint.Y} dipPoint={dipPoint.X},{dipPoint.Y} haveTray={haveTray}");

        var width = DesiredSize.Width;
        var height = DesiredSize.Height;
        var x = dipPoint.X - width / 2.0;
        var y = dipPoint.Y - height - 8.0;

        var work = SystemParameters.WorkArea;
        Left = Math.Max(work.Left, Math.Min(x, work.Right - width));
        Top = Math.Max(work.Top, Math.Min(y, work.Bottom - height));
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);

        if (IsLoaded && IsVisible)
            CloseWithAnimation();
    }

    protected override void OnClosed(EventArgs e)
    {
        LocalizationManager.LanguageChanged -= OnLanguageChanged;
        _main.ServiceStatusChanged -= UpdateStatus;
        base.OnClosed(e);
    }

    private void CloseWithAnimation()
    {
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(120));
        var slide = new DoubleAnimation(0, 20, TimeSpan.FromMilliseconds(120));

        CardSlide.BeginAnimation(TranslateTransform.YProperty, slide);
        fade.Completed += (_, _) => Close();
        BeginAnimation(OpacityProperty, fade);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Dispatcher.Invoke(ApplyLocalization);
    }
}
