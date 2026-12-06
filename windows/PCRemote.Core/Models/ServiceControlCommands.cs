namespace PCRemote.Core.Models;

public static class ServiceControlCommands
{
    public const string GetTrustedDevices = "GET_TRUSTED_DEVICES";
    public const string RemoveTrustedDevice = "REMOVE_TRUSTED_DEVICE";
    public const string BeginPairing = "BEGIN_PAIRING";
    public const string EndPairing = "END_PAIRING";
    public const string RegisterTrustedDevice = "REGISTER_TRUSTED_DEVICE";
    public const string ResetSecurity = "RESET_SECURITY";
    public const string StopService = "STOP_SERVICE";
    public const string RestartService = "RESTART_SERVICE";
}
