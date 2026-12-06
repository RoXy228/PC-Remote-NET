using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PCRemote.Core.Commands;
using PCRemote.Core.Localization;
using PCRemote.Core.Logging;
using PCRemote.Core.Models;
using PCRemote.Core.Security;
using PCRemote.Service.IPC;
using PCRemote.Service.Security;
using PCRemote.Service.SystemControl;
using System.Diagnostics;
using System.IO.Pipes;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

namespace PCRemote.Service;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;

    private const int Port = 5055;
    private const int MaxPacketSize = 64 * 1024;
    private const int MaxConcurrentClients = 50;
    private const int DefaultPairingWindowSeconds = 5 * 60;
    private const int RemoteRequestVersion = 2;
    private const int RequestEnvelopeVersion = 2;
    private const int UntrustedRequestMaxClockSkewSeconds = 30;
    private const int TrustedRequestMaxClockSkewSeconds = 10 * 60;
    private const string PairCommand = "PAIR";
    private static readonly byte[] RequestEnvelopePrefix = Encoding.ASCII.GetBytes("PCR2");
    private static readonly TimeSpan TlsHandshakeTimeout = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan LengthReadTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan PayloadReadTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ResponseWriteTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ClientIdleTimeout = TimeSpan.FromSeconds(15);

    private readonly SemaphoreSlim _clientLimiter = new(MaxConcurrentClients);
    private readonly object _securityGate = new();
    private readonly TrustedDeviceStore _trustedDevices = new();
    private readonly FileLogger _fileLogger = new();
    private readonly NonceManager _nonceManager = new();
    private readonly RateLimiter _rateLimiter = new();
    private readonly ShutdownTimer _shutdownTimer = new();
    private readonly PairingSessionManager _pairingSession = new();

    private X509Certificate2 _certificate = TlsCertificateManager.GetOrCreateCertificate();
    private bool _hasClientConnected;
    private int? _pairingOwnerProcessId;

    public Worker(ILogger<Worker> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        TryDeleteLegacySharedKey();

        _logger.LogInformation(LocalizationManager.GetString(StringKeys.ServiceStartedLog));
        _fileLogger.Log(LocalizationManager.GetString(StringKeys.ServiceStartedLog));

        FirewallManager.EnsureRule(Port);

        var controlPipeTask = OperatingSystem.IsWindows()
            ? RunControlPipeServerAsync(stoppingToken)
            : Task.CompletedTask;
        var listener = new TcpListener(IPAddress.Any, Port);
        listener.Start();

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(stoppingToken);

                var clientIp = ((IPEndPoint)client.Client.RemoteEndPoint!).Address.ToString();
                if (_rateLimiter.IsBlocked(clientIp))
                {
                    _fileLogger.Log($"Blocked IP {clientIp} rejected on accept.");
                    client.Close();
                    continue;
                }

                var acquired = await _clientLimiter.WaitAsync(TimeSpan.FromMilliseconds(500), stoppingToken);
                if (!acquired)
                {
                    _fileLogger.LogError($"Connection pool exhausted ({MaxConcurrentClients}/{MaxConcurrentClients}). Rejecting connection from {clientIp}.");
                    client.Close();
                    continue;
                }

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await HandleClient(client, stoppingToken);
                    }
                    finally
                    {
                        _clientLimiter.Release();
                    }
                });
            }
        }

        catch (OperationCanceledException)
        {
        }
        finally
        {
            listener.Stop();

            try
            {
                await controlPipeTask;
            }
            catch (OperationCanceledException)
            {
            }
        }
    }

    [SupportedOSPlatform("windows")]
    private async Task RunControlPipeServerAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                using var server = NamedPipeSecurityFactory.CreateServiceControlServer(
                    ServicePipeNames.ControlPipe);

                await server.WaitForConnectionAsync(token);

                using var pipeCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                pipeCts.CancelAfter(TimeSpan.FromSeconds(5));

                using var reader = new StreamReader(
                    server,
                    Encoding.UTF8,
                    detectEncodingFromByteOrderMarks: false,
                    bufferSize: 1024,
                    leaveOpen: true);

                ServiceControlResponse response;

                var access = ControlPipeAuthorization.GetClientAccess(server);
                if (access == PipeClientAccess.None)
                {
                    response = new ServiceControlResponse
                    {
                        Ok = false,
                        ErrorCode = ErrorCodes.Unauthorized,
                        Message = LocalizationManager.GetString(StringKeys.AdminRequiredMessage)
                    };
                }
                else
                {
                    var requestJson = await ReadLineWithLimitAsync(reader, 65536, pipeCts.Token);
                    if (string.IsNullOrWhiteSpace(requestJson))
                    {
                        response = new ServiceControlResponse
                        {
                            Ok = false,
                            ErrorCode = ErrorCodes.InvalidPacket,
                            Message = LocalizationManager.GetString(StringKeys.InvalidRequestFormatError)
                        };
                    }
                    else
                    {
                        var request = JsonSerializer.Deserialize<ServiceControlRequest>(requestJson);
                        response = request == null
                            ? new ServiceControlResponse
                            {
                                Ok = false,
                                ErrorCode = ErrorCodes.InvalidPacket,
                                Message = LocalizationManager.GetString(StringKeys.InvalidRequestFormatError)
                            }
                            : HandleControlRequest(
                                request,
                                access,
                                ControlPipeAuthorization.GetInstalledPairingClientProcessId(server));
                    }
                }

                await WriteControlResponseAsync(server, response, pipeCts.Token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                _fileLogger.LogError("Таймаут операции именованного канала (лимит 5 с).");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Control pipe error");
                _fileLogger.LogError($"Control pipe error: {ex}");
            }
        }
    }

    private static async Task<string?> ReadLineWithLimitAsync(TextReader reader, int maxChars, CancellationToken token)
    {
        var sb = new StringBuilder();
        var buffer = new char[1];
        while (await reader.ReadAsync(buffer.AsMemory(0, 1), token) > 0)
        {
            var ch = buffer[0];
            if (ch == '\r')
                continue;
            if (ch == '\n')
                return sb.ToString();

            sb.Append(ch);
            if (sb.Length > maxChars)
                throw new InvalidDataException("Control pipe request exceeded maximum size limit.");
        }

        return sb.Length > 0 ? sb.ToString() : null;
    }

    private ServiceControlResponse HandleControlRequest(
        ServiceControlRequest request,
        PipeClientAccess access,
        int? pairingClientProcessId)
    {
        var command = request.Command.Trim().ToUpperInvariant();

        if ((command is ServiceControlCommands.BeginPairing
            or ServiceControlCommands.EndPairing
            or ServiceControlCommands.RegisterTrustedDevice)
            && pairingClientProcessId is null)
        {
            return new ServiceControlResponse
            {
                Ok = false,
                ErrorCode = ErrorCodes.Unauthorized,
                Message = "Сопряжение разрешено только приложению PC Remote."
            };
        }

        if ((command is ServiceControlCommands.EndPairing or ServiceControlCommands.RegisterTrustedDevice)
            && _pairingOwnerProcessId != pairingClientProcessId)
        {
            return new ServiceControlResponse
            {
                Ok = false,
                ErrorCode = ErrorCodes.Unauthorized,
                Message = "Сеанс сопряжения принадлежит другому процессу PC Remote."
            };
        }

        if (command is ServiceControlCommands.StopService
            or ServiceControlCommands.RestartService
            or ServiceControlCommands.ResetSecurity)
        {
            if (access != PipeClientAccess.Administrator)
            {
                return new ServiceControlResponse
                {
                    Ok = false,
                    ErrorCode = ErrorCodes.Unauthorized,
                    Message = LocalizationManager.GetString(StringKeys.AdminRequiredMessage)
                };
            }
        }

        return command switch
        {
            ServiceControlCommands.GetTrustedDevices => new ServiceControlResponse
            {
                Ok = true,
                Data = JsonSerializer.Serialize(_trustedDevices.GetAllInfos())
            },
            ServiceControlCommands.RemoveTrustedDevice => RemoveTrustedDevice(request.DeviceId),
            ServiceControlCommands.BeginPairing => BeginPairing(request.DurationSeconds, pairingClientProcessId!.Value),
            ServiceControlCommands.EndPairing => EndPairing(),
            ServiceControlCommands.RegisterTrustedDevice => RegisterTrustedDevice(request.Data, pairingClientProcessId!.Value),
            ServiceControlCommands.ResetSecurity => ResetSecurity(),
            ServiceControlCommands.StopService => StopService(),
            ServiceControlCommands.RestartService => RestartService(),
            _ => new ServiceControlResponse
            {
                Ok = false,
                ErrorCode = ErrorCodes.InvalidPacket,
                Message = LocalizationManager.GetString(StringKeys.InvalidCommandError)
            }
        };
    }

    private static async Task WriteControlResponseAsync(
        Stream stream,
        ServiceControlResponse response,
        CancellationToken token)
    {
        var payload = JsonSerializer.Serialize(response) + Environment.NewLine;
        var bytes = Encoding.UTF8.GetBytes(payload);
        await stream.WriteAsync(bytes, token);
        await stream.FlushAsync(token);
    }


    private ServiceControlResponse RemoveTrustedDevice(string? deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return new ServiceControlResponse
            {
                Ok = false,
                ErrorCode = ErrorCodes.InvalidPacket,
                Message = LocalizationManager.GetString(StringKeys.InvalidRequestFormatError)
            };
        }

        var removed = _trustedDevices.Remove(deviceId);
        if (removed)
            PipeClient.Send(ServicePipeEvents.TrustedDevicesChanged);

        return new ServiceControlResponse
        {
            Ok = removed,
            ErrorCode = removed ? null : ErrorCodes.DeviceNotTrusted,
            Message = removed ? null : "Device not found"
        };
    }

    private ServiceControlResponse BeginPairing(int durationSeconds, int ownerProcessId)
    {
        var requestedDurationSeconds = durationSeconds <= 0
            ? DefaultPairingWindowSeconds
            : durationSeconds;

        var pairingSession = _pairingSession.Begin(TimeSpan.FromSeconds(requestedDurationSeconds));
        _pairingOwnerProcessId = ownerProcessId;
        var payload = new PairingSessionInfo
        {
            PairingKeyBase64 = Convert.ToBase64String(pairingSession.PairingKey),
            TlsFingerprint = TlsCertificateManager.GetCertificateFingerprintSha256(),
            ExpiresAtUtc = pairingSession.ExpiresAtUtc
        };

        return new ServiceControlResponse
        {
            Ok = true,
            Data = JsonSerializer.Serialize(payload)
        };
    }

    private ServiceControlResponse EndPairing()
    {
        _pairingSession.End();
        _pairingOwnerProcessId = null;

        return new ServiceControlResponse
        {
            Ok = true
        };
    }

    private ServiceControlResponse RegisterTrustedDevice(string? data, int ownerProcessId)
    {
        if (!_pairingSession.IsActive() || _pairingOwnerProcessId != ownerProcessId)
        {
            return new ServiceControlResponse
            {
                Ok = false,
                ErrorCode = ErrorCodes.Unauthorized,
                Message = "Сеанс сопряжения не активен."
            };
        }

        if (string.IsNullOrWhiteSpace(data))
        {
            return new ServiceControlResponse
            {
                Ok = false,
                ErrorCode = ErrorCodes.InvalidPacket,
                Message = LocalizationManager.GetString(StringKeys.InvalidRequestFormatError)
            };
        }

        RegisterTrustedDeviceRequest? req;
        try
        {
            req = JsonSerializer.Deserialize<RegisterTrustedDeviceRequest>(data);
        }
        catch
        {
            return new ServiceControlResponse
            {
                Ok = false,
                ErrorCode = ErrorCodes.InvalidPacket,
                Message = LocalizationManager.GetString(StringKeys.InvalidRequestFormatError)
            };
        }

        if (req == null ||
            string.IsNullOrWhiteSpace(req.DeviceId) ||
            string.IsNullOrWhiteSpace(req.DeviceName) ||
            string.IsNullOrWhiteSpace(req.DevicePublicKey))
        {
            return new ServiceControlResponse
            {
                Ok = false,
                ErrorCode = ErrorCodes.InvalidPacket,
                Message = LocalizationManager.GetString(StringKeys.InvalidRequestFormatError)
            };
        }

        try
        {
            var keyBytes = Convert.FromBase64String(req.DevicePublicKey);
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(keyBytes, out _);
        }
        catch (Exception ex)
        {
            _fileLogger.LogError($"Invalid device public key during registration: {ex.Message}");
            return new ServiceControlResponse
            {
                Ok = false,
                ErrorCode = ErrorCodes.InvalidSignature,
                Message = "Invalid device public key."
            };
        }

        var transportKeyBase64 = GenerateTransportKeyBase64();
        var pairedDevice = _trustedDevices.RegisterOrUpdate(
            req.DeviceId.Trim(),
            req.DeviceName.Trim(),
            req.DevicePublicKey.Trim(),
            transportKeyBase64);

        PipeClient.Send($"{ServicePipeEvents.PairedPrefix}{pairedDevice.DeviceName}");
        PipeClient.Send(ServicePipeEvents.TrustedDevicesChanged);

        _pairingSession.End();
        _pairingOwnerProcessId = null;

        var responseData = new RegisterTrustedDeviceResponse
        {
            TransportKeyBase64 = transportKeyBase64,
            TlsFingerprint = TlsCertificateManager.GetCertificateFingerprintSha256()
        };


        return new ServiceControlResponse
        {
            Ok = true,
            Data = JsonSerializer.Serialize(responseData)
        };
    }

    private ServiceControlResponse ResetSecurity()
    {
        _pairingSession.End();
        _pairingOwnerProcessId = null;
        _trustedDevices.Clear();
        RotateSecurityAssets();
        TryDeleteLegacySharedKey();
        _hasClientConnected = false;

        PipeClient.Send(ServicePipeEvents.TrustedDevicesChanged);
        PipeClient.Send(ServicePipeEvents.PairingReset);

        return new ServiceControlResponse
        {
            Ok = true
        };
    }

    private ServiceControlResponse StopService()
    {
        return ExecuteServiceCommand("stop");
    }

    private ServiceControlResponse RestartService()
    {
        return ExecuteServiceCommand("restart");
    }

    private ServiceControlResponse ExecuteServiceCommand(string action)
    {
        try
        {
            const string serviceName = "PCRemoteService";
            var arguments = action.Equals("restart", StringComparison.OrdinalIgnoreCase)
                ? $"/c sc stop \"{serviceName}\" && ping 127.0.0.1 -n 3 > nul && sc start \"{serviceName}\""
                : $"/c sc stop \"{serviceName}\"";

            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });

            _fileLogger.Log($"Service control command scheduled: {action}");

            return new ServiceControlResponse
            {
                Ok = true
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to execute service control command {Action}", action);
            _fileLogger.LogError($"Failed to execute service control command {action}: {ex}");

            return new ServiceControlResponse
            {
                Ok = false,
                Message = ex.Message
            };
        }
    }

    private async Task HandleClient(TcpClient client, CancellationToken token)
    {
        var ip = ((IPEndPoint)client.Client.RemoteEndPoint!).Address.ToString();

        if (_rateLimiter.IsBlocked(ip))
        {
            _fileLogger.Log($"Blocked IP {ip} dropped.");
            client.Close();
            return;
        }

        _fileLogger.Log(LocalizationManager.GetString(StringKeys.RequestReceivedLogFormat, ip));

        try
        {
            client.NoDelay = true;
            client.ReceiveTimeout = (int)ClientIdleTimeout.TotalMilliseconds;
            client.SendTimeout = (int)ClientIdleTimeout.TotalMilliseconds;

            var certificate = GetCertificateSnapshot();

            using var idleTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            RefreshClientIdleTimeout(idleTimeoutCts);

            using var networkStream = client.GetStream();
            using var stream = new SslStream(networkStream, leaveInnerStreamOpen: false);

            await RunClientStepAsync(
                ct => stream.AuthenticateAsServerAsync(
                    new SslServerAuthenticationOptions
                    {
                        ServerCertificate = certificate,
                        ClientCertificateRequired = false,
                        EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                        CertificateRevocationCheckMode = X509RevocationMode.NoCheck
                    },
                    ct),
                idleTimeoutCts,
                token,
                TlsHandshakeTimeout,
                $"TLS handshake timed out for {ip}");

            var lengthBuffer = new byte[4];
            await RunClientStepAsync(
                ct => stream.ReadExactlyAsync(lengthBuffer, ct).AsTask(),
                idleTimeoutCts,
                token,
                LengthReadTimeout,
                $"Timed out while reading packet length from {ip}");

            var length = BitConverter.ToInt32(lengthBuffer, 0);
            if (length <= 0 || length > MaxPacketSize)
            {
                _fileLogger.Log(LocalizationManager.GetString(StringKeys.InvalidPacketSizeLogFormat, length));
                _rateLimiter.RegisterFailure(ip);
                client.Close();
                return;
            }

            var buffer = new byte[length];
            await RunClientStepAsync(
                ct => stream.ReadExactlyAsync(buffer, ct).AsTask(),
                idleTimeoutCts,
                token,
                PayloadReadTimeout,
                $"Timed out while reading packet payload from {ip}");

            var requestContext = ResolveRequestContext(buffer);
            var request = requestContext.Request;
            var isTrustedDeviceRequest = IsTrustedDeviceId(request.DeviceId);

            _fileLogger.Log(LocalizationManager.GetString(StringKeys.JsonReceivedLogFormat, requestContext.Json));

            if (_rateLimiter.IsBlocked(ip))
            {
                await SendResponseWithTimeoutAsync(
                    stream,
                    requestContext.Crypto,
                    new RemoteResponse
                    {
                        Ok = false,
                        ErrorCode = ErrorCodes.RateLimited,
                        Message = LocalizationManager.GetString(StringKeys.TooManyFailedAttemptsError)
                    },
                    idleTimeoutCts,
                    token);

                client.Close();
                return;
            }

            if (string.IsNullOrWhiteSpace(request.Command) || request.Command.Length > 50)
            {
                _rateLimiter.RegisterFailure(ip);
                await SendResponseWithTimeoutAsync(stream, requestContext.Crypto,
                    new RemoteResponse
                    {
                        Ok = false,
                        ErrorCode = ErrorCodes.InvalidPacket,
                        Message = LocalizationManager.GetString(StringKeys.InvalidCommandError)
                    },
                    idleTimeoutCts,
                    token);

                return;
            }

            if (request.Version != RemoteRequestVersion)
            {
                _fileLogger.Log(LocalizationManager.GetString(StringKeys.UnsupportedVersionLogFormat, request.Version));

                _rateLimiter.RegisterFailure(ip);
                await SendResponseWithTimeoutAsync(stream, requestContext.Crypto,
                    new RemoteResponse
                    {
                        Ok = false,
                        ErrorCode = ErrorCodes.InvalidVersion,
                        Message = LocalizationManager.GetString(StringKeys.UnsupportedProtocolVersionError)
                    },
                    idleTimeoutCts,
                    token);

                return;
            }

            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var diff = Math.Abs(now - request.Timestamp);
            var maxClockSkewSeconds = isTrustedDeviceRequest
                ? TrustedRequestMaxClockSkewSeconds
                : UntrustedRequestMaxClockSkewSeconds;

            if (diff > maxClockSkewSeconds)
            {
                _fileLogger.Log(LocalizationManager.GetString(StringKeys.ExpiredRequestLog));

                _rateLimiter.RegisterFailure(ip);
                await SendResponseWithTimeoutAsync(stream, requestContext.Crypto,
                    new RemoteResponse
                    {
                        Ok = false,
                        ErrorCode = ErrorCodes.ExpiredRequest,
                        Message = LocalizationManager.GetString(StringKeys.RequestExpiredError)
                    },
                    idleTimeoutCts,
                    token);

                return;
            }

            if (!_nonceManager.Validate(request.Nonce, request.Timestamp))
            {
                _fileLogger.Log(LocalizationManager.GetString(StringKeys.ReplayDetectedLog));

                _rateLimiter.RegisterFailure(ip);
                await SendResponseWithTimeoutAsync(stream, requestContext.Crypto,
                    new RemoteResponse
                    {
                        Ok = false,
                        ErrorCode = ErrorCodes.ReplayDetected,
                        Message = LocalizationManager.GetString(StringKeys.ReplayAttackDetectedError)
                    },
                    idleTimeoutCts,
                    token);

                return;
            }

            var deviceAuth = AuthenticateDevice(request);
            if (!deviceAuth.Ok)
            {
                _rateLimiter.RegisterFailure(ip);
                _fileLogger.Log($"Authentication failed from {ip}: {deviceAuth.AuditMessage}");

                await SendResponseWithTimeoutAsync(stream, requestContext.Crypto,
                    new RemoteResponse
                    {
                        Ok = false,
                        ErrorCode = deviceAuth.ErrorCode,
                        Message = deviceAuth.Message
                    },
                    idleTimeoutCts,
                    token);

                return;
            }


            _fileLogger.Log($"Authenticated device: {deviceAuth.Device!.DeviceName} ({deviceAuth.Device.DeviceId})");

            _rateLimiter.RegisterSuccess(ip);

            if (!deviceAuth.Registered)
                PipeClient.Send(ServicePipeEvents.TrustedDevicesChanged);

            if (deviceAuth.Registered)
            {
                PipeClient.Send($"{ServicePipeEvents.PairedPrefix}{deviceAuth.Device!.DeviceName}");
                PipeClient.Send(ServicePipeEvents.TrustedDevicesChanged);

                await SendResponseWithTimeoutAsync(stream, requestContext.Crypto,
                    new RemoteResponse
                    {
                        Ok = true,
                        Message = $"Device paired: {deviceAuth.Device.DeviceName}",
                        Data = BuildPairingResponseData(deviceAuth.Device, deviceAuth.IssuedTransportKeyBase64)
                    },
                    idleTimeoutCts,
                    token);

                return;
            }

            if (!_hasClientConnected)
            {
                _hasClientConnected = true;
                PipeClient.Send($"CONNECTED|{deviceAuth.Device!.DeviceName}");
            }

            if (request.Command.Equals(PairCommand, StringComparison.OrdinalIgnoreCase))
            {
                await SendResponseWithTimeoutAsync(stream, requestContext.Crypto,
                    new RemoteResponse
                    {
                        Ok = true,
                        Message = $"Device paired: {deviceAuth.Device!.DeviceName}",
                        Data = BuildPairingResponseData(deviceAuth.Device, deviceAuth.IssuedTransportKeyBase64)
                    },
                    idleTimeoutCts,
                    token);

                return;
            }

            if (!TryBuildResponseMessage(request.Command, out var result))
            {
                _rateLimiter.RegisterFailure(ip);
                await SendResponseWithTimeoutAsync(
                    stream,
                    requestContext.Crypto,
                    new RemoteResponse
                    {
                        Ok = false,
                        ErrorCode = ErrorCodes.InvalidPacket,
                        Message = LocalizationManager.GetString(StringKeys.InvalidCommandError)
                    },
                    idleTimeoutCts,
                    token);

                return;
            }

            if (result == null)
            {
                await SendResponseWithTimeoutAsync(
                    stream,
                    requestContext.Crypto,
                    new RemoteResponse
                    {
                        Ok = true,
                        Data = BuildTransportUpgradeData(deviceAuth.IssuedTransportKeyBase64)
                    },
                    idleTimeoutCts,
                    token);
                return;
            }

            var response = new RemoteResponse
            {
                Ok = true,
                Message = result,
                Data = BuildTransportUpgradeData(deviceAuth.IssuedTransportKeyBase64)
            };

            await SendResponseWithTimeoutAsync(stream, requestContext.Crypto, response, idleTimeoutCts, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (TimeoutException ex)
        {
            _logger.LogWarning(ex, "Client timed out: {Ip}", ip);
            _fileLogger.LogError(ex.Message);
            _rateLimiter.RegisterFailure(ip);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, LocalizationManager.GetString(StringKeys.ClientHandlingErrorLog));
            _fileLogger.LogError(ex.ToString());
            _rateLimiter.RegisterFailure(ip);
        }
        finally
        {
            client.Close();
        }
    }

    private bool TryBuildResponseMessage(string command, out string? result)
    {
        result = null;
        var cmd = command.ToUpperInvariant();

        if (cmd.StartsWith("SHUTDOWN:", StringComparison.Ordinal))
        {
            if (!TryParsePositiveDelay(cmd, out var minutes))
                return false;

            _shutdownTimer.StartShutdown(minutes);
            result = LocalizationManager.GetString(StringKeys.ShutdownScheduledResponseFormat, minutes);
            return true;
        }

        if (cmd.StartsWith("REBOOT:", StringComparison.Ordinal))
        {
            if (!TryParsePositiveDelay(cmd, out var minutes))
                return false;

            _shutdownTimer.StartReboot(minutes);
            result = LocalizationManager.GetString(StringKeys.RebootScheduledResponseFormat, minutes);
            return true;
        }

        if (cmd == "CANCEL")
        {
            _shutdownTimer.Cancel();
            result = LocalizationManager.GetString(StringKeys.TimerCancelledResponse);
            return true;
        }

        if (cmd == "SHUTDOWN")
        {
            _shutdownTimer.Cancel();
            CommandExecutor.ShutdownNow();
            result = LocalizationManager.GetString(StringKeys.ShutdownResponse);
            return true;
        }

        if (cmd == "REBOOT")
        {
            _shutdownTimer.Cancel();
            CommandExecutor.RebootNow();
            result = LocalizationManager.GetString(StringKeys.RebootResponse);
            return true;
        }

        if (cmd == "STATUS")
            return true;

        PipeClient.Send(cmd);
        result = LocalizationManager.GetString(StringKeys.CommandForwardedResponse);
        return true;
    }

    private bool IsTrustedDeviceId(string? deviceId)
    {
        return !string.IsNullOrWhiteSpace(deviceId) &&
               _trustedDevices.TryGet(deviceId, out _);
    }

    private DeviceAuthenticationResult AuthenticateDevice(RemoteRequest request)

    {
        if (!DeviceRequestVerifier.HasDeviceIdentity(request))
        {
            return DeviceAuthenticationResult.Failed("Device identity is missing");
        }

        var command = request.Command.ToUpperInvariant();

        if (_trustedDevices.TryGet(request.DeviceId, out var trustedDevice))
        {
            if (!DeviceRequestVerifier.Verify(request, trustedDevice.PublicKeyBase64))
            {
                return DeviceAuthenticationResult.Failed(
                    $"Invalid signature for trusted device {request.DeviceId}");
            }

            var device = _trustedDevices.MarkSeen(request.DeviceId, request.DeviceName);
            string? issuedTransportKeyBase64 = null;

            if (string.IsNullOrWhiteSpace(trustedDevice.TransportKeyBase64))
            {
                issuedTransportKeyBase64 = GenerateTransportKeyBase64();
                device = _trustedDevices.UpdateTransportKey(request.DeviceId, issuedTransportKeyBase64);
            }

            return DeviceAuthenticationResult.Succeeded(device, issuedTransportKeyBase64);
        }

        if (command != PairCommand)
        {
            return DeviceAuthenticationResult.Failed(
                $"Unknown device {request.DeviceId} attempted command {command}");
        }

        if (!_pairingSession.IsActive())
        {
            return DeviceAuthenticationResult.Failed(
                $"Unknown device {request.DeviceId} attempted pairing while pairing mode was inactive");
        }

        if (!DeviceRequestVerifier.Verify(request, request.DevicePublicKey))
        {
            return DeviceAuthenticationResult.Failed(
                $"Invalid pairing signature for device {request.DeviceId}");
        }

        var transportKeyBase64 = GenerateTransportKeyBase64();
        var pairedDevice = _trustedDevices.RegisterOrUpdate(
            request.DeviceId,
            request.DeviceName,
            request.DevicePublicKey,
            transportKeyBase64);

        _pairingSession.End();
        _pairingOwnerProcessId = null;

        return DeviceAuthenticationResult.Paired(pairedDevice, transportKeyBase64);
    }

    private X509Certificate2 GetCertificateSnapshot()
    {
        lock (_securityGate)
        {
            return _certificate;
        }
    }

    private void RotateSecurityAssets()
    {
        lock (_securityGate)
        {
            _certificate = TlsCertificateManager.RotateCertificate();
        }
    }

    private void TryDeleteLegacySharedKey()
    {
        try
        {
            if (File.Exists(ProgramDataPaths.KeyPath))
                File.Delete(ProgramDataPaths.KeyPath);
        }
        catch (Exception ex)
        {
            _fileLogger.LogError($"Failed to delete legacy shared key: {ex}");
        }
    }

    private IncomingRequestContext ResolveRequestContext(byte[] packet)
    {
        if (!IsRequestEnvelopePacket(packet))
            throw new InvalidDataException("Missing request envelope prefix");

        return ResolveEnvelopeRequestContext(packet);
    }

    private IncomingRequestContext ResolveEnvelopeRequestContext(byte[] packet)
    {
        var envelope = ParseRequestEnvelope(packet);
        var payload = Convert.FromBase64String(envelope.PayloadBase64);

        if (_trustedDevices.TryGet(envelope.DeviceId, out var trustedDevice))
        {
            if (!TryDecodeBase64Key(trustedDevice.TransportKeyBase64, out var transportKey))
                throw new InvalidDataException(
                    $"Trusted device {envelope.DeviceId} has no valid transport key");

            return TryCreateRequestContext(
                payload,
                transportKey,
                envelope.DeviceId)
                ?? throw new InvalidDataException(
                    $"Unable to decrypt request payload for trusted device {envelope.DeviceId}");
        }

        if (_pairingSession.TryGetTransportKey(out var pairingKey))
        {
            return TryCreateRequestContext(
                payload,
                pairingKey,
                envelope.DeviceId)
                ?? throw new InvalidDataException(
                    $"Unable to decrypt request payload for unknown device {envelope.DeviceId}");
        }

        throw new InvalidDataException(
            $"Unable to decrypt request payload for unknown device {envelope.DeviceId}");
    }

    private static bool IsRequestEnvelopePacket(byte[] packet)
    {
        return packet.AsSpan().StartsWith(RequestEnvelopePrefix);
    }

    private static RemoteRequestEnvelope ParseRequestEnvelope(byte[] packet)
    {
        if (packet.Length <= RequestEnvelopePrefix.Length)
            throw new InvalidDataException("Invalid request envelope");

        var json = Encoding.UTF8.GetString(
            packet,
            RequestEnvelopePrefix.Length,
            packet.Length - RequestEnvelopePrefix.Length);

        var envelope = JsonSerializer.Deserialize<RemoteRequestEnvelope>(json);
        if (envelope == null ||
            envelope.Version != RequestEnvelopeVersion ||
            string.IsNullOrWhiteSpace(envelope.DeviceId) ||
            string.IsNullOrWhiteSpace(envelope.PayloadBase64))
        {
            throw new InvalidDataException("Invalid request envelope");
        }

        return envelope;
    }

    private static IncomingRequestContext? TryCreateRequestContext(
        byte[] encryptedPayload,
        byte[] key,
        string? expectedDeviceId)
    {
        try
        {
            var crypto = new CryptoService(key);
            var decrypted = crypto.Decrypt(encryptedPayload);
            var json = Encoding.UTF8.GetString(decrypted);
            var request = JsonSerializer.Deserialize<RemoteRequest>(json);

            if (request == null)
                return null;

            if (!string.IsNullOrWhiteSpace(expectedDeviceId) &&
                !string.Equals(request.DeviceId, expectedDeviceId, StringComparison.Ordinal))
            {
                return null;
            }

            return new IncomingRequestContext(request, crypto, json);
        }
        catch
        {
            return null;
        }
    }

    private static bool TryDecodeBase64Key(string keyBase64, out byte[] key)
    {
        try
        {
            key = Convert.FromBase64String(keyBase64);
            return key.Length == 32;
        }
        catch
        {
            key = [];
            return false;
        }
    }

    private static string GenerateTransportKeyBase64()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    }

    private static bool TryParsePositiveDelay(string command, out int minutes)
    {
        minutes = 0;

        var separatorIndex = command.IndexOf(':');
        if (separatorIndex < 0 || separatorIndex == command.Length - 1)
            return false;

        return int.TryParse(command[(separatorIndex + 1)..], out minutes) && minutes > 0;
    }

    private static Dictionary<string, object?> BuildPairingResponseData(
        TrustedDevice device,
        string? transportKeyBase64)
    {
        var data = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["device_id"] = device.DeviceId,
            ["device_name"] = device.DeviceName
        };

        if (!string.IsNullOrWhiteSpace(transportKeyBase64))
            data["transport_key"] = transportKeyBase64;

        return data;
    }

    private static object? BuildTransportUpgradeData(string? transportKeyBase64)
    {
        if (string.IsNullOrWhiteSpace(transportKeyBase64))
            return null;

        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["transport_key"] = transportKeyBase64
        };
    }

    private async Task SendResponseWithTimeoutAsync(
        Stream stream,
        CryptoService crypto,
        RemoteResponse response,
        CancellationTokenSource idleTimeoutCts,
        CancellationToken serviceToken)
    {
        await RunClientStepAsync(
            ct => SendResponse(stream, crypto, response, ct),
            idleTimeoutCts,
            serviceToken,
            ResponseWriteTimeout,
            "Timed out while writing response");
    }

    private static async Task RunClientStepAsync(
        Func<CancellationToken, Task> action,
        CancellationTokenSource idleTimeoutCts,
        CancellationToken serviceToken,
        TimeSpan operationTimeout,
        string timeoutMessage)
    {
        RefreshClientIdleTimeout(idleTimeoutCts);

        using var stepTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(idleTimeoutCts.Token);
        stepTimeoutCts.CancelAfter(operationTimeout);

        try
        {
            await action(stepTimeoutCts.Token);
            RefreshClientIdleTimeout(idleTimeoutCts);
        }
        catch (OperationCanceledException ex) when (!serviceToken.IsCancellationRequested)
        {
            throw new TimeoutException(timeoutMessage, ex);
        }
    }

    private static void RefreshClientIdleTimeout(CancellationTokenSource idleTimeoutCts)
    {
        idleTimeoutCts.CancelAfter(ClientIdleTimeout);
    }

    private static async Task SendResponse(Stream stream, CryptoService crypto, RemoteResponse response, CancellationToken token)
    {
        var json = JsonSerializer.Serialize(response);
        var encrypted = crypto.Encrypt(Encoding.UTF8.GetBytes(json));
        var length = BitConverter.GetBytes(encrypted.Length);

        await stream.WriteAsync(length, token);
        await stream.WriteAsync(encrypted, token);
    }

    private sealed class IncomingRequestContext
    {
        public IncomingRequestContext(
            RemoteRequest request,
            CryptoService crypto,
            string json)
        {
            Request = request;
            Crypto = crypto;
            Json = json;
        }

        public RemoteRequest Request { get; }
        public CryptoService Crypto { get; }
        public string Json { get; }
    }

    private sealed class DeviceAuthenticationResult
    {
        private DeviceAuthenticationResult(
            bool ok,
            TrustedDevice? device,
            bool registered,
            string? errorCode,
            string? message,
            string? auditMessage,
            string? issuedTransportKeyBase64)
        {
            Ok = ok;
            Device = device;
            Registered = registered;
            ErrorCode = errorCode;
            Message = message;
            AuditMessage = auditMessage;
            IssuedTransportKeyBase64 = issuedTransportKeyBase64;
        }

        public bool Ok { get; }
        public TrustedDevice? Device { get; }
        public bool Registered { get; }
        public string? ErrorCode { get; }
        public string? Message { get; }
        public string? AuditMessage { get; }
        public string? IssuedTransportKeyBase64 { get; }

        public static DeviceAuthenticationResult Succeeded(
            TrustedDevice device,
            string? issuedTransportKeyBase64) =>
            new(true, device, false, null, null, null, issuedTransportKeyBase64);

        public static DeviceAuthenticationResult Paired(
            TrustedDevice device,
            string issuedTransportKeyBase64) =>
            new(true, device, true, null, null, null, issuedTransportKeyBase64);

        public static DeviceAuthenticationResult Failed(string auditMessage) =>
            new(
                false,
                null,
                false,
                ErrorCodes.AuthenticationFailed,
                LocalizationManager.GetString(StringKeys.AuthenticationFailedError),
                auditMessage,
                null);
    }
}
