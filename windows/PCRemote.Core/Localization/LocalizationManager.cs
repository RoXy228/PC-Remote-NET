using System.Globalization;
using System.Resources;
using System.Text.Json;

namespace PCRemote.Core.Localization;

public static class LocalizationManager
{
    private static readonly ResourceManager ResourceManager = new("PCRemote.Core.Resources.Strings", typeof(LocalizationManager).Assembly);
    private static readonly object SyncRoot = new();

    private static AppLanguage _currentLanguage = AppLanguage.English;
    private static CultureInfo _currentCulture = CultureInfo.GetCultureInfo("en");
    private static bool _initialized;
    private static DateTime _lastSettingsWriteUtc = DateTime.MinValue;

    public static event EventHandler? LanguageChanged;

    public static void Initialize()
    {
        lock (SyncRoot)
        {
            ApplyLanguageInternal(LoadLanguageInternal(), raiseEvent: false);
            _initialized = true;
        }
    }

    public static void ApplyLanguage(AppLanguage language)
    {
        EnsureInitialized();

        lock (SyncRoot)
        {
            ApplyLanguageInternal(language, raiseEvent: true);
        }
    }

    public static AppLanguage GetCurrentLanguage()
    {
        EnsureInitialized();
        RefreshFromSettingsIfNeeded();

        lock (SyncRoot)
        {
            return _currentLanguage;
        }
    }

    public static AppLanguage GetSystemLanguage()
    {
        return CultureInfo.InstalledUICulture.Name.StartsWith("ru", StringComparison.OrdinalIgnoreCase)
            ? AppLanguage.Russian
            : AppLanguage.English;
    }

    public static void SaveLanguage(AppLanguage language)
    {
        var folder = GetSettingsDirectory();
        Directory.CreateDirectory(folder);

        var path = GetSettingsPath();
        var json = JsonSerializer.Serialize(new LocalizationSettings
        {
            Language = language
        }, new JsonSerializerOptions
        {
            WriteIndented = true
        });

        File.WriteAllText(path, json);
        _lastSettingsWriteUtc = File.GetLastWriteTimeUtc(path);
    }

    public static AppLanguage LoadLanguage()
    {
        EnsureInitialized();
        return LoadLanguageInternal();
    }

    public static CultureInfo CurrentCulture
    {
        get
        {
            EnsureInitialized();
            RefreshFromSettingsIfNeeded();

            lock (SyncRoot)
            {
                return _currentCulture;
            }
        }
    }

    public static string GetString(string key, params object[] args)
    {
        EnsureInitialized();
        RefreshFromSettingsIfNeeded();

        string value;

        lock (SyncRoot)
        {
            value = ResourceManager.GetString(key, _currentCulture)
                ?? ResourceManager.GetString(key, CultureInfo.GetCultureInfo("en"))
                ?? key;
        }

        return args.Length == 0
            ? value
            : string.Format(CurrentCulture, value, args);
    }

    private static void EnsureInitialized()
    {
        if (_initialized)
            return;

        Initialize();
    }

    private static void RefreshFromSettingsIfNeeded()
    {
        var path = GetSettingsPath();
        if (!File.Exists(path))
            return;

        var lastWriteUtc = File.GetLastWriteTimeUtc(path);
        if (lastWriteUtc <= _lastSettingsWriteUtc)
            return;

        lock (SyncRoot)
        {
            if (lastWriteUtc <= _lastSettingsWriteUtc)
                return;

            ApplyLanguageInternal(LoadLanguageInternal(), raiseEvent: true);
        }
    }

    private static void ApplyLanguageInternal(AppLanguage language, bool raiseEvent)
    {
        _currentLanguage = language == AppLanguage.FollowSystem
            ? GetSystemLanguage()
            : language;

        _currentCulture = _currentLanguage == AppLanguage.Russian
            ? CultureInfo.GetCultureInfo("ru-RU")
            : CultureInfo.GetCultureInfo("en");

        CultureInfo.CurrentCulture = _currentCulture;
        CultureInfo.CurrentUICulture = _currentCulture;
        CultureInfo.DefaultThreadCurrentCulture = _currentCulture;
        CultureInfo.DefaultThreadCurrentUICulture = _currentCulture;

        if (File.Exists(GetSettingsPath()))
            _lastSettingsWriteUtc = File.GetLastWriteTimeUtc(GetSettingsPath());

        if (raiseEvent)
            LanguageChanged?.Invoke(null, EventArgs.Empty);
    }

    private static AppLanguage LoadLanguageInternal()
    {
        var path = GetSettingsPath();
        if (!File.Exists(path))
            return AppLanguage.FollowSystem;

        try
        {
            var json = File.ReadAllText(path);
            var settings = JsonSerializer.Deserialize<LocalizationSettings>(json);
            return settings?.Language ?? AppLanguage.FollowSystem;
        }
        catch
        {
            return AppLanguage.FollowSystem;
        }
    }

    private static string GetSettingsDirectory()
    {
        return Security.ProgramDataPaths.RootDirectory;
    }

    private static string GetSettingsPath()
    {
        return Security.ProgramDataPaths.SettingsPath;
    }

    private sealed class LocalizationSettings
    {
        public AppLanguage Language { get; set; } = AppLanguage.FollowSystem;
    }
}
