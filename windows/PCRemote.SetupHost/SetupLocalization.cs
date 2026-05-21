using System.Globalization;

namespace PCRemote.SetupHost;

internal static class SetupLocalization
{
    private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo RussianCulture = CultureInfo.GetCultureInfo("ru-RU");

    private static readonly IReadOnlyDictionary<string, string> English = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["WindowTitle"] = "PC Remote Setup",
        ["ShellTitle"] = "PC Remote Setup",
        ["ProductTitle"] = "PC Remote",
        ["ProductIntro"] = "Control your PC from your phone, keep the main actions within reach, and get started without extra setup noise.",
        ["KeyPointsTitle"] = "What you can do",
        ["KeyPoint1"] = "Send the main control and power commands from your phone",
        ["KeyPoint2"] = "Connect the phone to your PC in just a few steps",
        ["KeyPoint3"] = "Start using the app right after installation",
        ["StepsTitle"] = "Setup steps",
        ["StepWelcome"] = "1. Requirements check",
        ["StepDirectory"] = "2. Install folder",
        ["StepGroup"] = "3. Start menu folder",
        ["StepReady"] = "4. Confirmation",
        ["StepInstalling"] = "5. Installing",
        ["StepFinish"] = "6. Finish",
        ["SidebarFootnote"] = "After installation, open the app and pair your phone.",
        ["PageWelcomeTitle"] = "Before installation",
        ["PageWelcomeSubtitle"] = "Let's avoid the most common network issues before the first launch.",
        ["WelcomeCardTitle"] = "Stable connection before setup",
        ["WelcomeBody1"] = "An active VPN or proxy can break address discovery, phone pairing, or regular control commands.",
        ["WelcomeBody2"] = "For the most predictable first run, it is better to temporarily disable those tunnels.",
        ["WelcomeHint"] = "This applies to both the Windows service and the mobile client.",
        ["WelcomeCheckbox"] = "I understand the possible VPN and proxy limitations",
        ["PageDirectoryTitle"] = "Install folder",
        ["PageDirectorySubtitle"] = "Choose where PC Remote will be installed.",
        ["DirectoryQuestion"] = "Where do you want to install PC Remote?",
        ["DirectoryDescription"] = "PC Remote will be installed to the following folder. Click Next to continue. If you want to select another folder, click Browse.",
        ["Browse"] = "Browse...",
        ["PageGroupTitle"] = "Start menu shortcuts",
        ["PageGroupSubtitle"] = "Choose where PC Remote shortcuts will appear in the Start menu.",
        ["GroupQuestion"] = "Where should setup create shortcuts?",
        ["GroupDescription"] = "Setup will create shortcuts in the following Start menu folder. Click Next to continue. If you want to select another folder, click Browse.",
        ["PageReadyTitle"] = "Ready to install",
        ["PageReadySubtitle"] = "Review the settings and start the installation.",
        ["ReadyQuestion"] = "Setup is ready to install PC Remote on your computer.",
        ["ReadyDescription"] = "Click Install to continue, or Back if you want to review or change the installation settings.",
        ["SummaryInstallDir"] = "Installation folder",
        ["SummaryGroup"] = "Start menu folder",
        ["PageInstallingTitle"] = "Installing",
        ["PageInstallingSubtitle"] = "Please wait while PC Remote is installed on your computer.",
        ["InstallingQuestion"] = "Please wait while PC Remote is installed on your computer.",
        ["PreparingInstall"] = "Preparing installation...",
        ["StartingInnerSetup"] = "Starting the installation engine...",
        ["CopyingFiles"] = "Copying application files...",
        ["RegisteringSystemSettings"] = "Applying system settings...",
        ["SavingUninstallInfo"] = "Saving uninstall data...",
        ["InstallCompleted"] = "Installation completed.",
        ["PageFinishSuccessTitle"] = "Done",
        ["PageFinishSuccessSubtitle"] = "PC Remote is ready for the first launch.",
        ["PageFinishFailTitle"] = "Installation stopped",
        ["PageFinishFailSubtitle"] = "The internal installer could not complete the setup.",
        ["FinishSuccessTitle"] = "Installation completed",
        ["FinishSuccessBody"] = "PC Remote was successfully installed on your computer.",
        ["FinishFailTitle"] = "Installation did not complete",
        ["FinishFailBody"] = "The installation could not be completed.",
        ["LaunchAfterInstall"] = "Launch PC Remote",
        ["FooterHintWelcome"] = "It is best to disable VPN and proxy before you continue.",
        ["FooterHintDefault"] = "You can still adjust these choices before the installation starts.",
        ["FooterHintInstalling"] = "It is better not to close this window while installation is running.",
        ["FooterHintFinishSuccess"] = "You can launch the application right away.",
        ["FooterHintFinishFail"] = "Review the error details and try again.",
        ["ValidationWelcome"] = "Please confirm that you understand the VPN and proxy limitations.",
        ["ValidationDirectory"] = "Please enter a valid absolute installation folder.",
        ["ValidationGroup"] = "Please enter a Start menu folder name.",
        ["Back"] = "Back",
        ["Next"] = "Next",
        ["Install"] = "Install",
        ["Finish"] = "Finish",
        ["Cancel"] = "Cancel",
        ["SelectInstallFolder"] = "Select the PC Remote installation folder",
        ["SelectGroupFolder"] = "Select the Start menu folder for PC Remote shortcuts",
        ["InnerSetupMissing"] = "The installation engine was not embedded into this setup build.",
        ["InnerSetupStreamMissing"] = "The embedded installation engine could not be opened.",
        ["InnerSetupStartFailed"] = "The installation engine could not be started.",
        ["InnerSetupExitCode"] = "The installation engine exited with code {0}.",
        ["UnknownInstallError"] = "Unknown installation error."
    };

    private static readonly IReadOnlyDictionary<string, string> Russian = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["WindowTitle"] = "Установка PC Remote",
        ["ShellTitle"] = "PC Remote Setup",
        ["ProductTitle"] = "PC Remote",
        ["ProductIntro"] = "Управляйте компьютером с телефона, держите основные действия под рукой и начинайте пользоваться без лишнего визуального шума.",
        ["KeyPointsTitle"] = "Что можно делать",
        ["KeyPoint1"] = "Отправлять основные команды управления и питания с телефона",
        ["KeyPoint2"] = "Подключить телефон к ПК всего за несколько шагов",
        ["KeyPoint3"] = "Начать пользоваться приложением сразу после установки",
        ["StepsTitle"] = "Шаги установки",
        ["StepWelcome"] = "1. Проверка условий",
        ["StepDirectory"] = "2. Папка установки",
        ["StepGroup"] = "3. Папка меню «Пуск»",
        ["StepReady"] = "4. Подтверждение",
        ["StepInstalling"] = "5. Установка",
        ["StepFinish"] = "6. Завершение",
        ["SidebarFootnote"] = "После установки останется открыть приложение и привязать телефон.",
        ["PageWelcomeTitle"] = "Перед установкой",
        ["PageWelcomeSubtitle"] = "Уберём самые частые сетевые проблемы ещё до первого запуска.",
        ["WelcomeCardTitle"] = "Стабильное подключение перед настройкой",
        ["WelcomeBody1"] = "Активный VPN или proxy могут мешать поиску адреса, привязке телефона и обычным командам управления.",
        ["WelcomeBody2"] = "Если нужен максимально предсказуемый первый запуск, такие туннели лучше временно отключить.",
        ["WelcomeHint"] = "Это касается и Windows-сервиса, и мобильного клиента.",
        ["WelcomeCheckbox"] = "Я понимаю возможные ограничения VPN и proxy",
        ["PageDirectoryTitle"] = "Папка установки",
        ["PageDirectorySubtitle"] = "Выберите место, куда будет установлен PC Remote.",
        ["DirectoryQuestion"] = "В какую папку вы хотите установить PC Remote?",
        ["DirectoryDescription"] = "Программа установит PC Remote в следующую папку. Нажмите «Далее», чтобы продолжить. Если вы хотите выбрать другую папку, нажмите «Обзор».",
        ["Browse"] = "Обзор...",
        ["PageGroupTitle"] = "Ярлыки в меню «Пуск»",
        ["PageGroupSubtitle"] = "Выберите, где ярлыки PC Remote появятся в меню «Пуск».",
        ["GroupQuestion"] = "Где программа установки должна создать ярлыки?",
        ["GroupDescription"] = "Программа создаст ярлыки в следующей папке меню «Пуск». Нажмите «Далее», чтобы продолжить. Если вы хотите выбрать другую папку, нажмите «Обзор».",
        ["PageReadyTitle"] = "Всё готово",
        ["PageReadySubtitle"] = "Проверьте параметры и запустите установку.",
        ["ReadyQuestion"] = "Программа установки готова начать установку PC Remote на ваш компьютер.",
        ["ReadyDescription"] = "Нажмите «Установить», чтобы продолжить, или «Назад», если вы хотите просмотреть или изменить параметры установки.",
        ["SummaryInstallDir"] = "Папка установки",
        ["SummaryGroup"] = "Папка в меню «Пуск»",
        ["PageInstallingTitle"] = "Установка",
        ["PageInstallingSubtitle"] = "Подождите, пока PC Remote устанавливается на ваш компьютер.",
        ["InstallingQuestion"] = "Подождите, пока PC Remote устанавливается на ваш компьютер.",
        ["PreparingInstall"] = "Подготавливаем установку...",
        ["StartingInnerSetup"] = "Запускаем внутренний установщик...",
        ["CopyingFiles"] = "Копируем файлы приложения...",
        ["RegisteringSystemSettings"] = "Настраиваем системные параметры...",
        ["SavingUninstallInfo"] = "Сохраняем данные удаления...",
        ["InstallCompleted"] = "Установка завершена.",
        ["PageFinishSuccessTitle"] = "Готово",
        ["PageFinishSuccessSubtitle"] = "PC Remote готов к первому запуску.",
        ["PageFinishFailTitle"] = "Установка прервана",
        ["PageFinishFailSubtitle"] = "Внутренний установщик не смог завершить установку.",
        ["FinishSuccessTitle"] = "Установка завершена",
        ["FinishSuccessBody"] = "PC Remote был успешно установлен на ваш компьютер.",
        ["FinishFailTitle"] = "Установка не завершена",
        ["FinishFailBody"] = "Не удалось завершить установку.",
        ["LaunchAfterInstall"] = "Запустить PC Remote",
        ["FooterHintWelcome"] = "Перед продолжением лучше временно отключить VPN и proxy.",
        ["FooterHintDefault"] = "Эти параметры можно изменить до запуска установки.",
        ["FooterHintInstalling"] = "Во время установки окно лучше не закрывать.",
        ["FooterHintFinishSuccess"] = "Можно сразу запустить приложение.",
        ["FooterHintFinishFail"] = "Проверьте детали ошибки и попробуйте снова.",
        ["ValidationWelcome"] = "Нужно подтвердить, что вы понимаете ограничения VPN и proxy.",
        ["ValidationDirectory"] = "Укажите корректную абсолютную папку установки.",
        ["ValidationGroup"] = "Укажите имя папки для ярлыков меню «Пуск».",
        ["Back"] = "Назад",
        ["Next"] = "Далее",
        ["Install"] = "Установить",
        ["Finish"] = "Готово",
        ["Cancel"] = "Отмена",
        ["SelectInstallFolder"] = "Выберите папку установки PC Remote",
        ["SelectGroupFolder"] = "Выберите папку меню «Пуск» для ярлыков PC Remote",
        ["InnerSetupMissing"] = "Во внешний установщик не был встроен внутренний установочный движок.",
        ["InnerSetupStreamMissing"] = "Не удалось открыть встроенный установщик.",
        ["InnerSetupStartFailed"] = "Не удалось запустить внутренний установщик.",
        ["InnerSetupExitCode"] = "Внутренний установщик завершился с кодом {0}.",
        ["UnknownInstallError"] = "Неизвестная ошибка установки."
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
