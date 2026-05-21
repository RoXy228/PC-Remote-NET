using System.Diagnostics;
using System.IO;

namespace PCRemote.UninstallHost;

internal static class UninstallRunner
{
    public static int RunSilent(LaunchOptions options)
    {
        var uninstallerPath = FindUninstaller(options.InstallDirectory);
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = uninstallerPath,
            Arguments = BuildArguments(options.PassThroughArguments),
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = options.InstallDirectory
        });

        if (process is null)
        {
            return 1;
        }

        process.WaitForExit();
        return process.ExitCode;
    }

    public static string FindUninstaller(string installDirectory)
    {
        var uninstallerPath = Directory.EnumerateFiles(installDirectory, "unins*.exe")
            .Where(static path => Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase))
            .OrderBy(static path => path, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        return uninstallerPath
            ?? throw new InvalidOperationException(UninstallLocalization.Get("UninstallerMissing"));
    }

    public static string BuildArguments(IEnumerable<string> extraArguments)
    {
        var arguments = new List<string>
        {
            "/VERYSILENT",
            "/SUPPRESSMSGBOXES",
            "/NORESTART"
        };

        arguments.AddRange(extraArguments.Where(static arg =>
            !arg.Equals("/SILENT", StringComparison.OrdinalIgnoreCase) &&
            !arg.Equals("/VERYSILENT", StringComparison.OrdinalIgnoreCase)));

        return string.Join(" ", arguments);
    }
}
