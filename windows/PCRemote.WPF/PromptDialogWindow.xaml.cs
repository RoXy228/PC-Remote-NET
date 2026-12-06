using System.Linq;
using System.Windows;
using System.Windows.Input;
using MediaColor = System.Windows.Media.Color;
using ScaleTransform = System.Windows.Media.ScaleTransform;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace PCRemote.WPF;

public enum PromptDialogKind
{
    Info,
    Warning,
    Error
}

public partial class PromptDialogWindow : Window
{
    private bool _isClosing;

    public PromptDialogWindow(
        string title,
        string message,
        string primaryButtonText,
        string? secondaryButtonText = null,
        PromptDialogKind kind = PromptDialogKind.Info)
    {
        InitializeComponent();

        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        PrimaryButtonControl.Content = primaryButtonText;
        ApplyVisualKind(kind);

        if (string.IsNullOrWhiteSpace(secondaryButtonText))
        {
            SecondaryButtonControl.Visibility = Visibility.Collapsed;
        }
        else
        {
            SecondaryButtonControl.Content = secondaryButtonText;
        }

        Loaded += PromptDialogWindow_Loaded;
    }

    public static bool ShowConfirmation(
        Window? owner,
        string title,
        string message,
        string primaryButtonText,
        string secondaryButtonText,
        PromptDialogKind kind = PromptDialogKind.Warning)
    {
        var dialog = new PromptDialogWindow(title, message, primaryButtonText, secondaryButtonText, kind)
        {
            Owner = ResolveOwner(owner)
        };

        return dialog.ShowDialog() == true;
    }

    public static void ShowMessage(
        Window? owner,
        string title,
        string message,
        string buttonText,
        PromptDialogKind kind = PromptDialogKind.Info)
    {
        var dialog = new PromptDialogWindow(title, message, buttonText, kind: kind)
        {
            Owner = ResolveOwner(owner)
        };

        dialog.ShowDialog();
    }

    private static Window? ResolveOwner(Window? owner)
    {
        if (owner is { IsLoaded: true, IsVisible: true })
            return owner;

        return System.Windows.Application.Current?.Windows
            .OfType<Window>()
            .FirstOrDefault(window => window.IsActive && window.IsVisible);
    }

    private void PromptDialogWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Focus();

        if (Owner != null)
            Owner.Effect = new BlurEffect { Radius = 10 };

        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170));
        var scale = new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(170));

        BeginAnimation(OpacityProperty, fade);
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, scale);
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, scale);
    }

    private void Primary_Click(object sender, RoutedEventArgs e)
    {
        CloseWithAnimation(true);
    }

    private void Secondary_Click(object sender, RoutedEventArgs e)
    {
        CloseWithAnimation(false);
    }

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            CloseWithAnimation(false);
    }

    protected override void OnClosed(EventArgs e)
    {
        if (Owner != null)
            Owner.Effect = null;

        base.OnClosed(e);
    }

    private void CloseWithAnimation(bool? result)
    {
        if (_isClosing)
            return;

        _isClosing = true;

        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(140));
        var scale = new DoubleAnimation(1, 0.96, TimeSpan.FromMilliseconds(140));

        fade.Completed += (_, _) =>
        {
            if (Owner != null)
                Owner.Effect = null;

            DialogResult = result;
            Close();
        };

        BeginAnimation(OpacityProperty, fade);
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, scale);
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, scale);
    }

    private void ApplyVisualKind(PromptDialogKind kind)
    {
        var accent = kind switch
        {
            PromptDialogKind.Warning => MediaColor.FromRgb(0xD9, 0x4C, 0x5F),
            PromptDialogKind.Error => MediaColor.FromRgb(0xD9, 0x4C, 0x5F),
            _ => MediaColor.FromRgb(0x2E, 0x7B, 0xD6)
        };

        var bubble = kind switch
        {
            PromptDialogKind.Warning => MediaColor.FromRgb(0x3E, 0x18, 0x22),
            PromptDialogKind.Error => MediaColor.FromRgb(0x3E, 0x18, 0x22),
            _ => MediaColor.FromRgb(0x1C, 0x3A, 0x5D)
        };

        var glyph = kind switch
        {
            PromptDialogKind.Warning => "!",
            PromptDialogKind.Error => "×",
            _ => "i"
        };

        var foreground = MediaColor.FromRgb(0xFF, 0xFF, 0xFF);

        AccentBar.Background = new SolidColorBrush(accent);
        IconBubble.Background = new SolidColorBrush(bubble);
        IconText.Text = glyph;
        PrimaryButtonControl.Background = new SolidColorBrush(accent);
        PrimaryButtonControl.Foreground = new SolidColorBrush(foreground);
    }
}
