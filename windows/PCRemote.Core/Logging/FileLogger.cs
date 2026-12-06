using System.Text;
using PCRemote.Core.Localization;
using PCRemote.Core.Security;

namespace PCRemote.Core.Logging;

public class FileLogger
{
    private readonly object _lock = new();
    private readonly string _fallbackLogPath;
    private string _logPath;

    private const long MaxSizeBytes = 5 * 1024 * 1024;

    public FileLogger()
    {
        _fallbackLogPath = EnsureLogPath(ProgramDataPaths.UserRootDirectory, ProgramDataPaths.UserLogPath)
            ?? EnsureLogPath(Path.Combine(Path.GetTempPath(), "PCRemote"), Path.Combine(Path.GetTempPath(), "PCRemote", "logs.txt"))
            ?? Path.Combine(Path.GetTempPath(), "PCRemote", "logs.txt");
        _logPath = EnsureLogPath(ProgramDataPaths.RootDirectory, ProgramDataPaths.LogPath)
            ?? _fallbackLogPath;
    }

    public void Log(string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} | {message}";

        lock (_lock)
        {
            if (!TryAppendLine(_logPath, line) && !string.Equals(_logPath, _fallbackLogPath, StringComparison.OrdinalIgnoreCase))
            {
                _logPath = _fallbackLogPath;
                TryAppendLine(_logPath, line);
            }
        }
    }

    public void LogError(string message)
    {
        Log($"{LocalizationManager.GetString(StringKeys.ErrorPrefix)}: {message}");
    }

    private static string? EnsureLogPath(string folder, string logPath)
    {
        try
        {
            Directory.CreateDirectory(folder);

            using var stream = new FileStream(
                logPath,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.ReadWrite);

            return logPath;
        }
        catch
        {
            return null;
        }
    }

    private bool TryAppendLine(string logPath, string line)
    {
        try
        {
            RotateIfNeeded(logPath);
            File.AppendAllText(logPath, line + Environment.NewLine, Encoding.UTF8);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void RotateIfNeeded(string logPath)
    {
        if (!File.Exists(logPath))
            return;

        var info = new FileInfo(logPath);

        if (info.Length < MaxSizeBytes)
            return;

        var lines = File.ReadAllLines(logPath).ToList();

        var removeCount = lines.Count / 10;
        if (removeCount <= 0)
            removeCount = 1;

        lines.RemoveRange(0, removeCount);
        File.WriteAllLines(logPath, lines, Encoding.UTF8);
    }
}
