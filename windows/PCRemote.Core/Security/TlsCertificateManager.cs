using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace PCRemote.Core.Security;

public static class TlsCertificateManager
{
    private static readonly object Gate = new();

    public static X509Certificate2 GetOrCreateCertificate()
    {
        lock (Gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ProgramDataPaths.CertificatePath)!);

            if (File.Exists(ProgramDataPaths.CertificatePath))
                return LoadCertificate(File.ReadAllBytes(ProgramDataPaths.CertificatePath));

            return CreateAndPersistCertificate();
        }
    }

    public static X509Certificate2 RotateCertificate()
    {
        lock (Gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ProgramDataPaths.CertificatePath)!);
            return CreateAndPersistCertificate();
        }
    }

    public static string GetCertificateFingerprintSha256()
    {
        using var certificate = GetOrCreateCertificate();
        return Convert.ToHexString(SHA256.HashData(certificate.RawData));
    }

    private static X509Certificate2 LoadCertificate(byte[] pfx)
    {
        return new X509Certificate2(
            pfx,
            (string?)null,
            X509KeyStorageFlags.MachineKeySet |
            X509KeyStorageFlags.PersistKeySet |
            X509KeyStorageFlags.Exportable);
    }

    private static X509Certificate2 CreateAndPersistCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=PCRemote",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        request.CertificateExtensions.Add(
            new X509BasicConstraintsExtension(false, false, 0, true));

        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(
                X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment,
                true));

        request.CertificateExtensions.Add(
            new X509EnhancedKeyUsageExtension(
                new OidCollection
                {
                    new("1.3.6.1.5.5.7.3.1")
                },
                true));

        using var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddYears(10));

        var pfx = certificate.Export(X509ContentType.Pfx);
        File.WriteAllBytes(ProgramDataPaths.CertificatePath, pfx);
        SensitiveFileAcl.ProtectIfPossible(ProgramDataPaths.CertificatePath);

        return LoadCertificate(pfx);
    }
}
