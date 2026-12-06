using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using PCRemote.Core.Models;
using PCRemote.Core.Security;

namespace PCRemote.WPF.IPC;

public static class ServiceControlClient
{
    public static async Task<IReadOnlyList<TrustedDeviceInfo>> GetTrustedDevicesAsync()
    {
        var response = await SendAsync(new ServiceControlRequest
        {
            Command = ServiceControlCommands.GetTrustedDevices
        });

        return DeserializeData<List<TrustedDeviceInfo>>(response) ?? [];
    }

    public static async Task<RegisterTrustedDeviceResponse> RegisterTrustedDeviceAsync(
        string deviceId,
        string deviceName,
        string devicePublicKey)
    {
        var requestPayload = JsonSerializer.Serialize(new RegisterTrustedDeviceRequest
        {
            DeviceId = deviceId,
            DeviceName = deviceName,
            DevicePublicKey = devicePublicKey
        });

        var response = await SendAsync(new ServiceControlRequest
        {
            Command = ServiceControlCommands.RegisterTrustedDevice,
            Data = requestPayload
        });

        return DeserializeData<RegisterTrustedDeviceResponse>(response)
            ?? throw new InvalidOperationException("Missing device registration payload");
    }

    public static async Task<PairingSessionInfo> BeginPairingAsync(int durationSeconds)
    {
        var response = await SendAsync(new ServiceControlRequest
        {
            Command = ServiceControlCommands.BeginPairing,
            DurationSeconds = durationSeconds
        });

        return DeserializeData<PairingSessionInfo>(response)
            ?? throw new InvalidOperationException("Missing pairing payload");
    }

    public static async Task EndPairingAsync()
    {
        await SendAsync(new ServiceControlRequest
        {
            Command = ServiceControlCommands.EndPairing
        });
    }

    public static async Task RemoveTrustedDeviceAsync(string deviceId)
    {
        await SendAsync(new ServiceControlRequest
        {
            Command = ServiceControlCommands.RemoveTrustedDevice,
            DeviceId = deviceId
        });
    }

    public static async Task ResetSecurityAsync()
    {
        await SendAsync(new ServiceControlRequest
        {
            Command = ServiceControlCommands.ResetSecurity
        });
    }

    public static async Task StopServiceAsync()
    {
        await SendAsync(new ServiceControlRequest
        {
            Command = ServiceControlCommands.StopService
        });
    }

    public static async Task RestartServiceAsync()
    {
        await SendAsync(new ServiceControlRequest
        {
            Command = ServiceControlCommands.RestartService
        });
    }

    private static T? DeserializeData<T>(ServiceControlResponse response)
    {
        return string.IsNullOrWhiteSpace(response.Data)
            ? default
            : JsonSerializer.Deserialize<T>(response.Data);
    }

    private static async Task<ServiceControlResponse> SendAsync(ServiceControlRequest request)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var client = new NamedPipeClientStream(
            ".",
            ServicePipeNames.ControlPipe,
            PipeDirection.InOut,
            PipeOptions.Asynchronous,
            TokenImpersonationLevel.Impersonation);

        await client.ConnectAsync(cts.Token);

        using var reader = new StreamReader(
            client,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 1024,
            leaveOpen: true);
        using var writer = new StreamWriter(
            client,
            new UTF8Encoding(false),
            bufferSize: 1024,
            leaveOpen: true)
        {
            AutoFlush = true
        };

        await writer.WriteLineAsync(JsonSerializer.Serialize(request));
        var responseJson = await reader.ReadLineAsync();

        if (string.IsNullOrWhiteSpace(responseJson))
            throw new InvalidOperationException("Service control pipe returned no response");

        var response = JsonSerializer.Deserialize<ServiceControlResponse>(responseJson)
            ?? throw new InvalidOperationException("Invalid service control response");

        if (!response.Ok)
            throw new InvalidOperationException(response.Message ?? "Service control request failed");

        return response;
    }
}
