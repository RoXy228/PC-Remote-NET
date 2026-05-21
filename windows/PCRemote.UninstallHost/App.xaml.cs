using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace PCRemote.UninstallHost;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        UninstallLocalization.ApplyCulture();

        var options = LaunchOptions.Parse(e.Args);

        if (!options.IsTempRun)
        {
            RelaunchFromTemp(options);
            Shutdown();
            return;
        }

        if (options.IsSilent)
        {
            var exitCode = UninstallRunner.RunSilent(options);
            Shutdown(exitCode);
            return;
        }

        var window = new MainWindow(options);
        MainWindow = window;
        window.Show();
        base.OnStartup(e);
    }

    private static void RelaunchFromTemp(LaunchOptions options)
    {
        var sourceExe = Process.GetCurrentProcess().MainModule?.FileName
            ?? throw new InvalidOperationException(UninstallLocalization.Get("HostPathMissing"));
        var sourceDir = Path.GetDirectoryName(sourceExe)
            ?? throw new InvalidOperationException(UninstallLocalization.Get("HostPathMissing"));

        var tempDir = Path.Combine(
            Path.GetTempPath(),
            "PCRemoteUninstallHost",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        var targetExe = Path.Combine(tempDir, Path.GetFileName(sourceExe));
        File.Copy(sourceExe, targetExe, overwrite: true);

        var sourceConfig = sourceExe + ".config";
        var targetConfig = targetExe + ".config";
        if (File.Exists(sourceConfig))
        {
            File.Copy(sourceConfig, targetConfig, overwrite: true);
        }

        var arguments = new List<string>
        {
            "--temp-run",
            "--install-dir",
            sourceDir
        };

        if (options.IsSilent)
        {
            arguments.AddRange(options.PassThroughArguments);
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = targetExe,
            Arguments = string.Join(" ", arguments.Select(QuoteArgument)),
            UseShellExecute = false
        });
    }

    private static string QuoteArgument(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Contains(' '))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        return value;
    }
}
