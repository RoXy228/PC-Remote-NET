using PCRemote.Core.Localization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace PCRemote.WPF;

public partial class LanguageWindow : Window
{
    public LanguageWindow()
    {
        InitializeComponent();
        PopulateLanguageSelector();
        ApplyLocalization();

        LocalizationManager.LanguageChanged += OnLanguageChanged;
        Loaded += LanguageWindow_Loaded;
    }

    private void PopulateLanguageSelector()
    {
        LanguageComboBox.ItemsSource = new[]
        {
            new LanguageOption(AppLanguage.FollowSystem, LocalizationManager.GetString(StringKeys.LanguageOptionFollowSystem)),
            new LanguageOption(AppLanguage.English, LocalizationManager.GetString(StringKeys.LanguageOptionEnglish)),
            new LanguageOption(AppLanguage.Russian, LocalizationManager.GetString(StringKeys.LanguageOptionRussian))
        };

        LanguageComboBox.SelectedValue = LocalizationManager.LoadLanguage();
    }

    private void ApplyLocalization()
    {
        Title = LocalizationManager.GetString(StringKeys.LanguageWindowTitle);
        TitleText.Text = LocalizationManager.GetString(StringKeys.LanguageWindowTitle);
        LanguageLabelText.Text = LocalizationManager.GetString(StringKeys.LanguageSelectorLabel);
        SaveButtonControl.Content = LocalizationManager.GetString(StringKeys.SaveButton);
        CancelButtonControl.Content = LocalizationManager.GetString(StringKeys.CancelButton);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (LanguageComboBox.SelectedValue is AppLanguage language)
        {
            LocalizationManager.SaveLanguage(language);
            LocalizationManager.ApplyLanguage(language);
        }

        CloseWithAnimation(true);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        CloseWithAnimation(false);
    }

    private void LanguageWindow_Loaded(object? sender, RoutedEventArgs e)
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

    private void CloseWithAnimation(bool? result)
    {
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

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            CloseWithAnimation(false);
    }

    protected override void OnClosed(EventArgs e)
    {
        if (Owner != null)
            Owner.Effect = null;

        LocalizationManager.LanguageChanged -= OnLanguageChanged;
        base.OnClosed(e);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            PopulateLanguageSelector();
            ApplyLocalization();
        });
    }

    private sealed class LanguageOption
    {
        public LanguageOption(AppLanguage language, string displayName)
        {
            Language = language;
            DisplayName = displayName;
        }

        public AppLanguage Language { get; }
        public string DisplayName { get; }

        public override string ToString()
        {
            return DisplayName;
        }
    }
}
