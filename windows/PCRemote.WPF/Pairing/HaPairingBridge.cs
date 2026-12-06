using PCRemote.Core.Networking;
using PCRemote.Core.Models;
using PCRemote.Core.Security;
using PCRemote.WPF.IPC;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;

namespace PCRemote.WPF.Pairing;

/// <summary>Handles a secure one-time Home Assistant pairing activation from pcremote://.</summary>
internal static class HaPairingBridge
{
    private const int Port = 5055;
    private const string KdfInfoString = "PC_REMOTE_PAIRING_KEY_EXCHANGE_V2";

    public static async Task HandleAsync(string activation, Window? owner)
    {
        if (!TryParse(
            activation,
            out var callback,
            out var challenge,
            out var deviceId,
            out var deviceName,
            out var publicKeyBase64,
            out var ecdhKeyBase64,
            out var origin))
        {
            throw new InvalidOperationException("Invalid PC Remote pairing link.");
        }

        if (!IsAllowedCallback(callback, origin))
            throw new InvalidOperationException("Pairing callback address is not permitted.");

        ValidateKeys(publicKeyBase64, ecdhKeyBase64);

        var network = NetworkUtils.GetNetworkInfo();
        var computerName = Environment.MachineName;
        var haHost = callback.Authority;

        var isHttps = callback.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
        var connectionWarning = isHttps
            ? $"Подключение: Защищённое (HTTPS: {haHost})"
            : $"ВНИМАНИЕ: подключение работает по обычному незашифрованному HTTP в локальной сети ({haHost}). Данные сопряжения могут быть перехвачены в этой сети.";

        var message = $"Разрешить Home Assistant управлять этим компьютером?\n\n" +
            $"Узел Home Assistant: {haHost}\n" +
            $"{connectionWarning}\n\n" +
            $"Целевой компьютер: {computerName} ({network.IP})";

        var allowed = PromptDialogWindow.ShowConfirmation(
            owner,
            "PC Remote",
            message,
            "Разрешить",
            "Отмена",
            PromptDialogKind.Warning);

        if (!allowed)
            return;

        RegisterTrustedDeviceResponse registration;
        var pairingStarted = false;
        try
        {
            // Открываем сеанс сопряжения на 60 секунд перед регистрацией доверенного клиента
            await ServiceControlClient.BeginPairingAsync(60);
            pairingStarted = true;
            // Register the trusted client with the Windows Service over the local pipe.
            registration = await ServiceControlClient.RegisterTrustedDeviceAsync(
                deviceId,
                deviceName,
                publicKeyBase64);
        }

        catch
        {
            if (pairingStarted)
            {
                try
                {
                    await ServiceControlClient.EndPairingAsync();
                }
                catch { }
            }
            throw;
        }

        try
        {
            var rawTransportKey = Convert.FromBase64String(registration.TransportKeyBase64);

            // Derive shared secret and encrypt transport key using ephemeral ECDH + HKDF + AES-256-GCM
            using var winEcdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
            using var haEcdh = ECDiffieHellman.Create();
            haEcdh.ImportSubjectPublicKeyInfo(Convert.FromBase64String(ecdhKeyBase64), out _);

            var sharedSecret = winEcdh.DeriveRawSecretAgreement(haEcdh.PublicKey);
            var salt = Encoding.UTF8.GetBytes(challenge);
            var info = Encoding.UTF8.GetBytes(KdfInfoString);
            var aesKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, sharedSecret, 32, salt, info);

            var iv = RandomNumberGenerator.GetBytes(12);
            var ciphertext = new byte[rawTransportKey.Length];
            var tag = new byte[16];

            using (var aesGcm = new AesGcm(aesKey, 16))
            {
                aesGcm.Encrypt(iv, rawTransportKey, ciphertext, tag);
            }

            var winEcdhPubBase64 = Convert.ToBase64String(winEcdh.ExportSubjectPublicKeyInfo());

            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            var payload = new
            {
                challenge,
                profile = new
                {
                    local_ip = network.IP,
                    local_ips = network.LocalIps,
                    port = Port,
                    mac = network.MAC,
                    wol_port = 9,
                    wol_enabled = true,
                    tls_fingerprint = registration.TlsFingerprint,
                    device_id = deviceId,
                    device_name = deviceName,
                    encrypted_transport_key = Convert.ToBase64String(ciphertext),
                    iv = Convert.ToBase64String(iv),
                    tag = Convert.ToBase64String(tag),
                    ephemeral_public_key = winEcdhPubBase64
                }
            };

            using var response = await client.PostAsJsonAsync(callback, payload);
            response.EnsureSuccessStatusCode();
        }
        catch (Exception ex)
        {
            // Undo service registration if key exchange or Home Assistant callback fails.
            try
            {
                await ServiceControlClient.RemoveTrustedDeviceAsync(deviceId);
            }
            catch
            {
                // Игнорируем вторичную ошибку при откате
            }
            throw new InvalidOperationException($"Не удалось завершить сопряжение с Home Assistant: {ex.Message}", ex);
        }
        finally
        {
            try
            {
                await ServiceControlClient.EndPairingAsync();
            }
            catch { }
        }
    }


    private static bool IsAllowedCallback(Uri callback, string? origin)
    {
        if (!callback.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
            !callback.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(origin))
        {
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var originUri))
                return false;

            var callbackOrigin = $"{callback.Scheme}://{callback.Authority}";
            var expectedOrigin = $"{originUri.Scheme}://{originUri.Authority}";
            if (!string.Equals(callbackOrigin, expectedOrigin, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        // HTTPS is allowed for both remote and local
        if (callback.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return true;

        // HTTP is only allowed for local / private networks. This also supports
        // local DNS names such as server.lan without trusting an arbitrary suffix.
        try
        {
            var addresses = IPAddress.TryParse(callback.Host, out var literal)
                ? new[] { literal }
                : Dns.GetHostAddresses(callback.Host);

            return addresses.Length > 0 && addresses.All(IsLocalAddress);
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private static bool IsLocalAddress(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
            return true;

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = address.GetAddressBytes();
            return bytes[0] == 10 ||
                (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                (bytes[0] == 192 && bytes[1] == 168) ||
                (bytes[0] == 169 && bytes[1] == 254);
        }

        return address.IsIPv6SiteLocal || address.IsIPv6LinkLocal || address.IsIPv6UniqueLocal;
    }

    private static void ValidateKeys(string publicKeyBase64, string ecdhKeyBase64)
    {
        try
        {
            var pubBytes = Convert.FromBase64String(publicKeyBase64);
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(pubBytes, out _);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Invalid client public key: {ex.Message}", ex);
        }

        try
        {
            var ecdhBytes = Convert.FromBase64String(ecdhKeyBase64);
            using var ecdh = ECDiffieHellman.Create();
            ecdh.ImportSubjectPublicKeyInfo(ecdhBytes, out _);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Invalid challenge public key: {ex.Message}", ex);
        }
    }

    private static bool TryParse(
        string value,
        out Uri callback,
        out string challenge,
        out string deviceId,
        out string deviceName,
        out string publicKeyBase64,
        out string ecdhKeyBase64,
        out string? origin)
    {
        callback = null!;
        challenge = string.Empty;
        deviceId = string.Empty;
        deviceName = "Home Assistant";
        publicKeyBase64 = string.Empty;
        ecdhKeyBase64 = string.Empty;
        origin = null;

        if (!Uri.TryCreate(value, UriKind.Absolute, out var activation) ||
            !activation.Scheme.Equals("pcremote", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var values = activation.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .Where(part => part.Length == 2)
            .ToDictionary(
                part => DecodeQueryComponent(part[0]),
                part => DecodeQueryComponent(part[1]),
                StringComparer.OrdinalIgnoreCase);

        if (!values.TryGetValue("callback", out var callbackText) ||
            !Uri.TryCreate(callbackText, UriKind.Absolute, out callback!) ||
            !values.TryGetValue("challenge", out challenge!) ||
            string.IsNullOrWhiteSpace(challenge))
        {
            return false;
        }

        if (values.TryGetValue("origin", out var originText) && !string.IsNullOrWhiteSpace(originText))
            origin = originText;

        if (values.TryGetValue("device_id", out var devId) && !string.IsNullOrWhiteSpace(devId))
            deviceId = devId;
        else
            deviceId = Guid.NewGuid().ToString();

        if (values.TryGetValue("device_name", out var devName) && !string.IsNullOrWhiteSpace(devName))
            deviceName = devName;

        if (!values.TryGetValue("public_key", out publicKeyBase64!) || string.IsNullOrWhiteSpace(publicKeyBase64))
            return false;

        if (!values.TryGetValue("ecdh_key", out ecdhKeyBase64!) || string.IsNullOrWhiteSpace(ecdhKeyBase64))
            return false;

        return true;
    }

    private static string DecodeQueryComponent(string value) =>
        Uri.UnescapeDataString(value.Replace('+', ' '));
}
