using System;
using System.ServiceProcess;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using PCRemote.WPF.IPC;
using Microsoft.Win32;
using System.Diagnostics;
using PCRemote.Core.Logging;
using PCRemote.Core.Localization;
using PCRemote.WPF.Services;
using Application = System.Windows.Application;
using PCRemote.WPF.Pairing;

namespace PCRemote.WPF
{
    public partial class App : Application
    {
        private static Mutex? _mutex;
        private PipeServer _pipeServer = new();
        private readonly FileLogger _logger = new();
        private int _unexpectedDialogVisible;
        public static bool IsAutoStart { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            RegisterExceptionHandlers();

            // URI activation must be deferred until after the single-instance
            // check.  Previously a second process started pairing itself and
            // only then forwarded the URI to the primary process, which could
            // result in two prompts and a race for the one-time pairing slot.
            string? pairingActivation = null;

            if (e.Args.Length > 0)
            {
                if (e.Args[0] == "--autostart")
                {
                    IsAutoStart = true;
                }
                else if (e.Args[0].StartsWith("pcremote://", StringComparison.OrdinalIgnoreCase))
                {
                    pairingActivation = e.Args[0];
                }
                else
                {
                    HandleElevatedCommand(e.Args);
                    Shutdown();
                    return;
                }
            }

            bool createdNew;
            _mutex = new Mutex(true, "PCRemote_SingleInstance", out createdNew);

            if (!createdNew)
            {
                if (e.Args.Length > 0 && e.Args[0].StartsWith("pcremote://", StringComparison.OrdinalIgnoreCase))
                    // Do not fire-and-forget here: the secondary process is
                    // shut down immediately and can terminate before the
                    // asynchronous pipe write reaches the primary instance.
                    AppActivationPipe.TrySend(e.Args[0]);
                Shutdown();
                return;
            }

            EnsureAutoStart(); 

            base.OnStartup(e);

            _pipeServer.Start();
            AppActivationPipe.Start(activation =>
            {
                Dispatcher.BeginInvoke(() => HandlePairingActivation(activation));
                return Task.CompletedTask;
            });

            // The dispatcher and MainWindow are initialized only after
            // Application.OnStartup.  Queue the first activation now so the
            // confirmation dialog is shown by the primary UI instance.
            if (pairingActivation is not null)
                HandlePairingActivation(pairingActivation);
        }

        private void HandlePairingActivation(string activation)
        {
            Dispatcher.BeginInvoke(async () =>
            {
                try
                {
                    await HaPairingBridge.HandleAsync(activation, MainWindow);
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Home Assistant pairing failed: {ex}");
                    ShowUnexpectedErrorDialog();
                }
            });
        }
        private void RegisterExceptionHandlers()
        {
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnCurrentDomainUnhandledException;
            TaskScheduler.UnobservedTaskException += OnTaskSchedulerUnobservedTaskException;
        }
        private void EnsureAutoStart()
        {
            const string name = "PCRemote";

            using var key = Registry.CurrentUser.CreateSubKey(
                 @"Software\Microsoft\Windows\CurrentVersion\Run");

            if (key == null)
                return;

            string exePath = Process.GetCurrentProcess().MainModule!.FileName!;
            string expected = "\"" + exePath + "\" --autostart";

            var current = key.GetValue(name)?.ToString();

            if (current != expected)
            {
                key.SetValue(name, expected);
            }
        }
        private void HandleElevatedCommand(string[] args)
        {
            try
            {
                if (args[0] == "restart-service")
                {
                    ServiceLifecycleManager.ExecutePrimaryAction(_logger);
                    Environment.ExitCode = 0;
                    return;
                }

                if (args[0] == "stop-service")
                {
                    ServiceLifecycleManager.StopService(_logger);
                    Environment.ExitCode = 0;
                    return;
                }

                Environment.ExitCode = 1;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Elevated command failed: {string.Join(' ', args)} | {ex}");
                Environment.ExitCode = 1;
            }
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            _logger.LogError($"DispatcherUnhandledException: {e.Exception}");
            e.Handled = true;
            ShowUnexpectedErrorDialog();
        }

        private void OnTaskSchedulerUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            _logger.LogError($"TaskScheduler.UnobservedTaskException: {e.Exception}");
            e.SetObserved();
            ShowUnexpectedErrorDialog();
        }

        private void OnCurrentDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception exception)
                _logger.LogError($"AppDomain.CurrentDomain.UnhandledException: {exception}");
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
                        null,
                        LocalizationManager.GetString(StringKeys.ProductName),
                        LocalizationManager.GetString(StringKeys.UnexpectedUiErrorMessage),
                        LocalizationManager.GetString(StringKeys.OkButton),
                        PromptDialogKind.Error);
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
}
