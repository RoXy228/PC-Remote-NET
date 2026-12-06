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
        var settings = new LocalizationSettings
        {
            Language = language
        };

        var userSettingsSaved = TryWriteSettings(GetSettingsPath(), settings, updateTimestamp: true);
        TryWriteSettings(GetLegacySettingsPath(), settings, updateTimestamp: false);

        if (!userSettingsSaved)
            _lastSettingsWriteUtc = DateTime.MinValue;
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
        try
        {
            var path = GetExistingSettingsPath();
            if (path == null)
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
        catch
        {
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

        try
        {
            var path = GetExistingSettingsPath();
            _lastSettingsWriteUtc = path == null
                ? DateTime.MinValue
                : File.GetLastWriteTimeUtc(path);
        }
        catch
        {
            _lastSettingsWriteUtc = DateTime.MinValue;
        }

        if (raiseEvent)
            LanguageChanged?.Invoke(null, EventArgs.Empty);
    }

    private static AppLanguage LoadLanguageInternal()
    {
        try
        {
            var path = GetExistingSettingsPath();
            if (path == null)
                return AppLanguage.FollowSystem;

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
        return Security.ProgramDataPaths.UserRootDirectory;
    }

    private static string? GetExistingSettingsPath()
    {
        var userPath = GetSettingsPath();
        if (File.Exists(userPath))
            return userPath;

        var legacyPath = GetLegacySettingsPath();
        return File.Exists(legacyPath)
            ? legacyPath
            : null;
    }

    private static string GetSettingsPath()
    {
        return Security.ProgramDataPaths.UserSettingsPath;
    }

    private static string GetLegacySettingsPath()
    {
        return Security.ProgramDataPaths.SettingsPath;
    }

    private static bool TryWriteSettings(string path, LocalizationSettings settings, bool updateTimestamp)
    {
        try
        {
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(folder))
                Directory.CreateDirectory(folder);

            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions
            {
                WriteIndented = true
            });

            File.WriteAllText(path, json);

            if (updateTimestamp)
                _lastSettingsWriteUtc = File.GetLastWriteTimeUtc(path);

            return true;
        }
        catch
        {
            return false;
        }
    }

    private sealed class LocalizationSettings
    {
        public AppLanguage Language { get; set; } = AppLanguage.FollowSystem;
    }
}
