using System.IO.Pipes;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;

namespace PCRemote.Service.IPC;

internal enum PipeClientAccess
{
    None,
    ActiveConsoleUser,
    Administrator
}

[SupportedOSPlatform("windows")]
internal static class ControlPipeAuthorization
{
    public static int? GetInstalledPairingClientProcessId(NamedPipeServerStream server)
    {
        try
        {
            if (!GetNamedPipeClientProcessId(server.SafePipeHandle.DangerousGetHandle(), out var processId))
                return null;

            var clientProcessId = checked((int)processId);
            using var process = Process.GetProcessById(clientProcessId);
            var executablePath = process.MainModule?.FileName;
            if (string.IsNullOrWhiteSpace(executablePath))
                return null;

            var expectedPath = Path.Combine(AppContext.BaseDirectory, "PCRemote.exe");
            return string.Equals(
                Path.GetFullPath(executablePath),
                Path.GetFullPath(expectedPath),
                StringComparison.OrdinalIgnoreCase)
                ? clientProcessId
                : null;
        }
        catch
        {
            return null;
        }
    }

    public static PipeClientAccess GetClientAccess(NamedPipeServerStream server)
    {
        try
        {
            WindowsIdentity? identity = null;

            server.RunAsClient(() =>
            {
                identity = WindowsIdentity.GetCurrent(TokenAccessLevels.Query);
            });

            if (identity == null)
                return PipeClientAccess.None;

            using (identity)
            {
                var principal = new WindowsPrincipal(identity);
                if (principal.IsInRole(WindowsBuiltInRole.Administrator))
                    return PipeClientAccess.Administrator;

                var activeUserSid = TryGetActiveConsoleUserSid();
                if (activeUserSid != null && identity.User != null && activeUserSid.Equals(identity.User))
                    return PipeClientAccess.ActiveConsoleUser;

                return PipeClientAccess.None;
            }
        }
        catch
        {
            return PipeClientAccess.None;
        }
    }

    public static bool IsAuthorized(NamedPipeServerStream server) =>
        GetClientAccess(server) != PipeClientAccess.None;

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

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNamedPipeClientProcessId(IntPtr pipe, out uint clientProcessId);
}
