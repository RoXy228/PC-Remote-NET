namespace PCRemote.UninstallHost;

public sealed class LaunchOptions
{
    public bool IsTempRun { get; set; }

    public bool IsSilent { get; set; }

    public string InstallDirectory { get; set; } = AppContext.BaseDirectory;

    public IReadOnlyList<string> PassThroughArguments { get; set; } = Array.Empty<string>();

    public static LaunchOptions Parse(IReadOnlyList<string> args)
    {
        var installDirectory = AppContext.BaseDirectory;
        var isTempRun = false;
        var passThroughArguments = new List<string>();

        for (var index = 0; index < args.Count; index++)
        {
            var argument = args[index];
            if (argument.Equals("--temp-run", StringComparison.OrdinalIgnoreCase))
            {
                isTempRun = true;
                continue;
            }

            if (argument.Equals("--install-dir", StringComparison.OrdinalIgnoreCase) &&
                index + 1 < args.Count)
            {
                installDirectory = args[++index];
                continue;
            }

            passThroughArguments.Add(argument);
        }

        var isSilent = passThroughArguments.Any(static arg =>
            arg.Equals("/SILENT", StringComparison.OrdinalIgnoreCase) ||
            arg.Equals("/VERYSILENT", StringComparison.OrdinalIgnoreCase));

        return new LaunchOptions
        {
            IsTempRun = isTempRun,
            IsSilent = isSilent,
            InstallDirectory = installDirectory,
            PassThroughArguments = passThroughArguments
        };
    }
}
