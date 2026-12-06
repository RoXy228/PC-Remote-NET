namespace PCRemote.Core.Security;

public static class ProgramDataPaths
{
    public static string RootDirectory =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "PCRemote");

    public static string UserRootDirectory =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PCRemote");

    public static string KeyPath => Path.Combine(RootDirectory, "key.bin");

    public static string CertificatePath => Path.Combine(RootDirectory, "tls-cert.pfx");

    public static string TrustedDevicesPath => Path.Combine(RootDirectory, "trusted-devices.json");

    public static string SettingsPath => Path.Combine(RootDirectory, "settings.json");

    public static string UserSettingsPath => Path.Combine(UserRootDirectory, "settings.json");

    public static string LogPath => Path.Combine(RootDirectory, "logs.txt");

    public static string UserLogPath => Path.Combine(UserRootDirectory, "logs.txt");
}
