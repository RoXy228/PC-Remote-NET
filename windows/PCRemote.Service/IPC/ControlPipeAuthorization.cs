using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace PCRemote.Service.IPC;

internal static class ControlPipeAuthorization
{
    public static bool IsAuthorized(NamedPipeServerStream server)
    {
        try
        {
            WindowsIdentity? identity = null;

            server.RunAsClient(() =>
            {
                identity = WindowsIdentity.GetCurrent(TokenAccessLevels.Query);
            });

            if (identity == null)
                return false;

            using (identity)
            {
                var principal = new WindowsPrincipal(identity);
                if (principal.IsInRole(WindowsBuiltInRole.Administrator))
                    return true;

                var activeUserSid = TryGetActiveConsoleUserSid();
                return activeUserSid != null && activeUserSid.Equals(identity.User);
            }
        }
        catch
        {
            return false;
        }
    }

    private static SecurityIdentifier? TryGetActiveConsoleUserSid()
    {
        var sessionId = WTSGetActiveConsoleSessionId();
        if (sessionId == 0xFFFFFFFF)
            return null;

        if (!WTSQueryUserToken(sessionId, out var tokenHandle))
            return null;

        try
        {
            using var identity = new WindowsIdentity(tokenHandle);
            return identity.User;
        }
        finally
        {
            CloseHandle(tokenHandle);
        }
    }

    [DllImport("kernel32.dll")]
    private static extern uint WTSGetActiveConsoleSessionId();

    [DllImport("wtsapi32.dll", SetLastError = true)]
    private static extern bool WTSQueryUserToken(uint sessionId, out IntPtr tokenHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
}
