using System.Diagnostics;
using System.ServiceProcess;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using PCRemote.Core.Localization;
using PCRemote.Core.Logging;
using PCRemote.WPF.IPC;
using Application = System.Windows.Application;

namespace PCRemote.WPF;

public partial class App : Application
{
    private static Mutex? _mutex;
    private readonly PipeServer _pipeServer = new();
    private readonly FileLogger _logger = new();
    private int _unexpectedDialogVisible;

    public static bool IsAutoStart { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        LocalizationManager.Initialize();
        RegisterExceptionHandlers();

        if (e.Args.Length > 0)
        {
            if (e.Args[0] == "--autostart")
            {
                IsAutoStart = true;
            }
            else
            {
                HandleElevatedCommand(e.Args);
                Shutdown();
                return;
            }
        }

        _mutex = new Mutex(true, "PCRemote_SingleInstance", out var createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        EnsureAutoStart();

        base.OnStartup(e);
        _pipeServer.Start();
    }

    private void RegisterExceptionHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnCurrentDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnTaskSchedulerUnobservedTaskException;
    }

    private static void EnsureAutoStart()
    {
        const string name = "PCRemote";

        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (key == null)
            return;

        var exePath = Process.GetCurrentProcess().MainModule!.FileName!;
        var expected = $"\"{exePath}\" --autostart";
        var current = key.GetValue(name)?.ToString();

        if (current != expected)
            key.SetValue(name, expected);
    }

    private static void HandleElevatedCommand(string[] args)
    {
        try
        {
            if (args[0] == "restart-service")
            {
                using var sc = new ServiceController("PCRemoteService");

                if (sc.Status == ServiceControllerStatus.Running)
                {
                    sc.Stop();
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
                }

                sc.Start();
                sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(15));
            }

            if (args[0] == "stop-service")
            {
                using var sc = new ServiceController("PCRemoteService");

                if (sc.Status == ServiceControllerStatus.Running)
                {
                    sc.Stop();
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
                }
            }
        }
        catch (Exception ex)
        {
            new FileLogger().LogError($"Elevated command failed: {string.Join(' ', args)} | {ex}");
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogUnexpectedError("DispatcherUnhandledException", e.Exception);
        e.Handled = true;
        ShowUnexpectedErrorDialog();
    }

    private void OnTaskSchedulerUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LogUnexpectedError("TaskScheduler.UnobservedTaskException", e.Exception);
        e.SetObserved();
        ShowUnexpectedErrorDialog();
    }

    private void OnCurrentDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
            LogUnexpectedError("AppDomain.CurrentDomain.UnhandledException", exception);
    }

    private void LogUnexpectedError(string source, Exception exception)
    {
        _logger.LogError($"{source}: {exception}");
    }

    private void ShowUnexpectedErrorDialog()
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
            return;

        if (Interlocked.Exchange(ref _unexpectedDialogVisible, 1) == 1)
            return;

        try
        {
            Dispatcher.Invoke(() =>
            {
                PromptDialogWindow.ShowMessage(
                    Current?.MainWindow,
                    LocalizationManager.GetString(StringKeys.ProductName),
                    LocalizationManager.GetString(StringKeys.UnexpectedUiErrorMessage),
                    LocalizationManager.GetString(StringKeys.OkButton));
            });
        }
        catch
        {
        }
        finally
        {
            Interlocked.Exchange(ref _unexpectedDialogVisible, 0);
        }
    }
}
