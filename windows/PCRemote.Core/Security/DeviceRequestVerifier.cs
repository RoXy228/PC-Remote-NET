using PCRemote.Core.Models;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PCRemote.Core.Security;

public static class DeviceRequestVerifier
{
    public static bool HasDeviceIdentity(RemoteRequest request)
    {
        return !string.IsNullOrWhiteSpace(request.DeviceId) &&
               !string.IsNullOrWhiteSpace(request.DeviceName) &&
               !string.IsNullOrWhiteSpace(request.DevicePublicKey) &&
               !string.IsNullOrWhiteSpace(request.Signature);
    }

    public static bool Verify(RemoteRequest request, string publicKeyBase64)
    {
        try
        {
            var publicKey = Convert.FromBase64String(publicKeyBase64);
            var signature = Convert.FromBase64String(request.Signature);

            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(publicKey, out _);

            return ecdsa.VerifyData(
                BuildSignaturePayload(request),
                signature,
                HashAlgorithmName.SHA256,
                DSASignatureFormat.Rfc3279DerSequence);
        }
        catch
        {
            return false;
        }
    }

    public static byte[] BuildSignaturePayload(RemoteRequest request)
    {
        var payload = string.Join('\n',
            request.Version.ToString(CultureInfo.InvariantCulture),
            request.Timestamp.ToString(CultureInfo.InvariantCulture),
            request.Nonce ?? string.Empty,
            request.Command ?? string.Empty,
            request.Data ?? string.Empty,
            request.DeviceId ?? string.Empty,
            request.DeviceName ?? string.Empty,
            request.DevicePublicKey ?? string.Empty);

        return Encoding.UTF8.GetBytes(payload);
    }
}
