using System.IO.Pipes;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace PCRemote.Core.Security;

[SupportedOSPlatform("windows")]
public static class NamedPipeSecurityFactory
{
    public static NamedPipeServerStream CreateServiceControlServer(string pipeName)
    {
        return NamedPipeServerStreamAcl.Create(
            pipeName,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            0,
            0,
            CreateServiceControlPipeSecurity(),
            HandleInheritability.None,
            (PipeAccessRights)0);
    }

    public static NamedPipeServerStream CreateUserCommandServer(string pipeName)
    {
        return NamedPipeServerStreamAcl.Create(
            pipeName,
            PipeDirection.In,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            0,
            0,
            CreateUserCommandPipeSecurity(),
            HandleInheritability.None,
            (PipeAccessRights)0);
    }

    public static PipeSecurity CreateServiceControlPipeSecurity()
    {
        var security = CreateBaseSecurity();
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null),
            PipeAccessRights.ReadWrite,
            AccessControlType.Allow));
        return security;
    }

    public static PipeSecurity CreateUserCommandPipeSecurity()
    {
        var security = CreateBaseSecurity();
        var currentUserSid = WindowsIdentity.GetCurrent().User;

        if (currentUserSid != null)
        {
            security.AddAccessRule(new PipeAccessRule(
                currentUserSid,
                PipeAccessRights.FullControl,
                AccessControlType.Allow));
        }
        else
        {
            security.AddAccessRule(new PipeAccessRule(
                new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null),
                PipeAccessRights.ReadWrite,
                AccessControlType.Allow));
        }

        return security;
    }

    private static PipeSecurity CreateBaseSecurity()
    {
        var security = new PipeSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Allow));
        return security;
    }
}
