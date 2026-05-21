using System.Diagnostics;
using PCRemote.Core.Localization;

namespace PCRemote.Core.Commands;

public static class CommandExecutor
{
    public static string ExecuteImmediate(string command)
    {
        switch (command.ToUpperInvariant())
        {
            case "STATUS":
                return LocalizationManager.GetString(StringKeys.PcAvailableResponse);

            case "SHUTDOWN":
                ShutdownNow();
                return LocalizationManager.GetString(StringKeys.ShutdownResponse);

            case "REBOOT":
                RebootNow();
                return LocalizationManager.GetString(StringKeys.RebootResponse);

            default:
                return "UI_COMMAND";
        }
    }

    public static void ShutdownNow()
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = "shutdown",
            Arguments = "/s /t 0",
            CreateNoWindow = true,
            UseShellExecute = false
        });
    }

    public static void RebootNow()
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = "shutdown",
            Arguments = "/r /t 0",
            CreateNoWindow = true,
            UseShellExecute = false
        });
    }
}
