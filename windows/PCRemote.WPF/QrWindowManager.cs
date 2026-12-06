using System.Windows;
using PCRemote.Core.Models;

namespace PCRemote.WPF;

public static class QrWindowManager
{
    private static QrWindow? _window;

    public static bool? ShowDialog(
        Window owner,
        string externalIp,
        string localIp,
        IReadOnlyList<string> localIps,
        string mac,
        int port,
        PairingSessionInfo pairingSession)
    {
        if (_window != null)
            return false;

        _window = new QrWindow(externalIp, localIp, localIps, mac, port, pairingSession)
        {
            Owner = owner
        };
        _window.Closed += (_, _) => _window = null;
        return _window.ShowDialog();
    }

    public static void CloseIfOpen()
    {
        _window?.Close();
    }
}
