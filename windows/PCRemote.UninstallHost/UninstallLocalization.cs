using System.Globalization;

namespace PCRemote.UninstallHost;

internal static class UninstallLocalization
{
    private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo RussianCulture = CultureInfo.GetCultureInfo("ru-RU");

    private static readonly IReadOnlyDictionary<string, string> English = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["WindowTitle"] = "Uninstall PC Remote",
        ["ShellTitle"] = "PC Remote Uninstall",
        ["ProductTitle"] = "PC Remote",
        ["ProductIntro"] = "Remove PC Remote from this computer in the same clean style as the main app.",
        ["KeyPointsTitle"] = "What will be removed",
        ["KeyPoint1"] = "PC Remote desktop app and its files",
        ["KeyPoint2"] = "Background Windows service and firewall rule",
        ["KeyPoint3"] = "Start menu and desktop shortcuts",
        ["SidebarFootnote"] = "The mobile app on your phone is not removed automatically.",
        ["ConfirmTitle"] = "Remove PC Remote?",
        ["ConfirmSubtitle"] = "The app, service and local shortcuts will be removed from this computer.",
        ["ConfirmBody"] = "If PC Remote is currently running, it will be closed before removal starts.",
        ["Cancel"] = "Cancel",
        ["Uninstall"] = "Remove",
        ["Close"] = "Close",
        ["RemovingTitle"] = "Removing PC Remote",
        ["RemovingSubtitle"] = "Please wait while the app is removed from your computer.",
        ["RemovingQuestion"] = "The uninstall process is running.",
        ["RemovingStart"] = "Preparing removal...",
        ["RemovingStopApp"] = "Closing the app and stopping the service...",
        ["RemovingFiles"] = "Removing installed files...",
        ["RemovingCleanup"] = "Cleaning up uninstall data...",
        ["RemovingDone"] = "Removal completed.",
        ["FinishSuccessTitle"] = "PC Remote was removed",
        ["FinishSuccessBody"] = "The application was successfully removed from this computer.",
        ["FinishFailTitle"] = "Removal did not complete",
        ["FinishFailBody"] = "PC Remote could not be removed.",
        ["HostPathMissing"] = "The uninstall host path could not be resolved.",
        ["UninstallerMissing"] = "The internal uninstaller was not found in the application folder.",
        ["UninstallerStartFailed"] = "The internal uninstaller could not be started.",
        ["UninstallerExitCode"] = "The internal uninstaller exited with code {0}.",
        ["UnknownUninstallError"] = "Unknown removal error."
    };

    private static readonly IReadOnlyDictionary<string, string> Russian = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["WindowTitle"] = "Удаление PC Remote",
        ["ShellTitle"] = "Удаление PC Remote",
        ["ProductTitle"] = "PC Remote",
        ["ProductIntro"] = "Удалите PC Remote с этого компьютера в том же аккуратном стиле, что и основное приложение.",
        ["KeyPointsTitle"] = "Что будет удалено",
        ["KeyPoint1"] = "Настольное приложение PC Remote и его файлы",
        ["KeyPoint2"] = "Фоновый Windows-сервис и правило брандмауэра",
        ["KeyPoint3"] = "Ярлыки в меню «Пуск» и на рабочем столе",
        ["SidebarFootnote"] = "Приложение на телефоне автоматически не удаляется.",
        ["ConfirmTitle"] = "Удалить PC Remote?",
        ["ConfirmSubtitle"] = "Приложение, сервис и локальные ярлыки будут удалены с этого компьютера.",
        ["ConfirmBody"] = "Если PC Remote сейчас запущен, перед удалением он будет закрыт.",
        ["Cancel"] = "Отмена",
        ["Uninstall"] = "Удалить",
        ["Close"] = "Закрыть",
        ["RemovingTitle"] = "Удаляем PC Remote",
        ["RemovingSubtitle"] = "Подождите, пока приложение удаляется с этого компьютера.",
        ["RemovingQuestion"] = "Идёт процесс удаления.",
        ["RemovingStart"] = "Подготавливаем удаление...",
        ["RemovingStopApp"] = "Закрываем приложение и останавливаем сервис...",
        ["RemovingFiles"] = "Удаляем установленные файлы...",
        ["RemovingCleanup"] = "Очищаем данные удаления...",
        ["RemovingDone"] = "Удаление завершено.",
        ["FinishSuccessTitle"] = "PC Remote удалён",
        ["FinishSuccessBody"] = "Приложение успешно удалено с этого компьютера.",
        ["FinishFailTitle"] = "Удаление не завершено",
        ["FinishFailBody"] = "Не удалось удалить PC Remote.",
        ["HostPathMissing"] = "Не удалось определить путь к оболочке удаления.",
        ["UninstallerMissing"] = "Во внутренней папке приложения не найден uninstaller.",
        ["UninstallerStartFailed"] = "Не удалось запустить внутренний uninstaller.",
        ["UninstallerExitCode"] = "Внутренний uninstaller завершился с кодом {0}.",
        ["UnknownUninstallError"] = "Неизвестная ошибка удаления."
    };

    public static bool IsRussian { get; } =
        CultureInfo.InstalledUICulture.Name.StartsWith("ru", StringComparison.OrdinalIgnoreCase);

    public static CultureInfo CurrentCulture => IsRussian ? RussianCulture : EnglishCulture;

    public static void ApplyCulture()
    {
        CultureInfo.CurrentCulture = CurrentCulture;
        CultureInfo.CurrentUICulture = CurrentCulture;
        CultureInfo.DefaultThreadCurrentCulture = CurrentCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CurrentCulture;
    }

    public static string Get(string key)
    {
        var source = IsRussian ? Russian : English;
        if (source.TryGetValue(key, out var value))
        {
            return value;
        }

        return English.TryGetValue(key, out var fallback) ? fallback : key;
    }

    public static string Format(string key, params object[] args)
    {
        return string.Format(CurrentCulture, Get(key), args);
    }
}
