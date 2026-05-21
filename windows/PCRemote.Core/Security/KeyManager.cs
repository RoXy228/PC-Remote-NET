using System.Security.Cryptography;

namespace PCRemote.Core.Security;

public static class KeyManager
{
    private static readonly object Gate = new();

    public static byte[] GetOrCreateKey()
    {
        lock (Gate)
        {
            if (File.Exists(ProgramDataPaths.KeyPath))
                return File.ReadAllBytes(ProgramDataPaths.KeyPath);

            return WriteNewKey();
        }
    }

    public static byte[] RotateKey()
    {
        lock (Gate)
        {
            return WriteNewKey();
        }
    }

    public static string GetKeyBase64()
    {
        return Convert.ToBase64String(GetOrCreateKey());
    }

    private static byte[] WriteNewKey()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ProgramDataPaths.KeyPath)!);

        byte[] key = RandomNumberGenerator.GetBytes(32);
        File.WriteAllBytes(ProgramDataPaths.KeyPath, key);
        SensitiveFileAcl.ProtectIfPossible(ProgramDataPaths.KeyPath);

        return key;
    }
}
