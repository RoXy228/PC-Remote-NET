using System.Security.AccessControl;
using System.Security.Principal;

namespace PCRemote.Core.Security;

public static class SensitiveFileAcl
{
    public static void ProtectIfPossible(string path)
    {
        if (!OperatingSystem.IsWindows() || !File.Exists(path))
            return;

        try
        {
            var systemSid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var adminsSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);

            var security = new FileSecurity();
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            security.AddAccessRule(new FileSystemAccessRule(
                systemSid,
                FileSystemRights.FullControl,
                AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(
                adminsSid,
                FileSystemRights.FullControl,
                AccessControlType.Allow));

            var fileInfo = new FileInfo(path);
            fileInfo.SetAccessControl(security);
        }
        catch
        {
        }
    }
}
