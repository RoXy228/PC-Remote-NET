using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace PCRemote.WPF;

public partial class PromptDialogWindow : Window
{
    private bool _isClosing;

    public PromptDialogWindow(
        string title,
        string message,
        string primaryButtonText,
        string? secondaryButtonText = null)
    {
        InitializeComponent();

        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        PrimaryButtonControl.Content = primaryButtonText;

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
        string secondaryButtonText)
    {
        var dialog = new PromptDialogWindow(title, message, primaryButtonText, secondaryButtonText)
        {
            Owner = ResolveOwner(owner)
        };

        return dialog.ShowDialog() == true;
    }

    public static void ShowMessage(
        Window? owner,
        string title,
        string message,
        string buttonText)
    {
        var dialog = new PromptDialogWindow(title, message, buttonText)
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
        CardScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, scale);
        CardScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, scale);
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
        CardScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, scale);
        CardScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, scale);
    }
}
