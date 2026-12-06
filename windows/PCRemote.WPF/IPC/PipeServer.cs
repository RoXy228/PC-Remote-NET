using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using PCRemote.Core.Logging;
using PCRemote.Core.Models;
using PCRemote.Core.Security;
using WpfApp = System.Windows.Application;

namespace PCRemote.WPF.IPC;

public class PipeServer
{
    private readonly FileLogger _logger = new();

    [DllImport("user32.dll")]
    private static extern bool LockWorkStation();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(
        IntPtr hWnd,
        int Msg,
        IntPtr wParam,
        IntPtr lParam);

    private const int HWND_BROADCAST = 0xffff;
    private const int WM_SYSCOMMAND = 0x0112;
    private const int SC_MONITORPOWER = 0xF170;

    public void Start()
    {
        Task.Run(async () =>
        {
            while (true)
            {
                try
                {
                    using var server = NamedPipeSecurityFactory.CreateUserCommandServer(
                        ServicePipeNames.CommandPipe);

                    await server.WaitForConnectionAsync();

                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var command = await reader.ReadToEndAsync();

                    Execute(command);
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Command pipe error: {ex}");
                    await Task.Delay(1000);
                }
            }
        });
    }

    private void Execute(string command)
    {
        if (command.StartsWith(ServicePipeEvents.PairedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            WpfApp.Current?.Dispatcher?.BeginInvoke(() =>
            {
                QrWindowManager.CloseIfOpen();

                if (WpfApp.Current.MainWindow is MainWindow mainWindow)
                    _ = mainWindow.RefreshTrustedDevicesAsync();
            });

            return;
        }

        if (command.Equals(ServicePipeEvents.TrustedDevicesChanged, StringComparison.OrdinalIgnoreCase) ||
            command.Equals(ServicePipeEvents.PairingReset, StringComparison.OrdinalIgnoreCase))
        {
            WpfApp.Current?.Dispatcher?.BeginInvoke(() =>
            {
                if (command.Equals(ServicePipeEvents.PairingReset, StringComparison.OrdinalIgnoreCase))
                    QrWindowManager.CloseIfOpen();

                if (WpfApp.Current.MainWindow is MainWindow mainWindow)
                    _ = mainWindow.RefreshTrustedDevicesAsync();
            });

            return;
        }

        if (command.StartsWith("CONNECTED", StringComparison.OrdinalIgnoreCase))
            return;

        switch (command.ToUpperInvariant())
        {
            case "LOCK":
                LockWorkStation();
                break;

            case "SCREEN_OFF":
                SendMessage((IntPtr)HWND_BROADCAST,
                    WM_SYSCOMMAND,
                    (IntPtr)SC_MONITORPOWER,
                    (IntPtr)2);
                break;
        }
    }
}
