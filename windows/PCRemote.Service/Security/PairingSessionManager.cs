using System.Security.Cryptography;

namespace PCRemote.Service.Security;

internal sealed class PairingSessionManager
{
    private readonly object _gate = new();
    private DateTime _expiresAtUtc = DateTime.MinValue;
    private bool _isActive;
    private byte[]? _pairingKey;

    public PairingSessionState Begin(TimeSpan duration)
    {
        var boundedDuration = duration;
        if (boundedDuration < TimeSpan.FromMinutes(2))
            boundedDuration = TimeSpan.FromMinutes(2);

        if (boundedDuration > TimeSpan.FromMinutes(5))
            boundedDuration = TimeSpan.FromMinutes(5);

        lock (_gate)
        {
            _expiresAtUtc = DateTime.UtcNow.Add(boundedDuration);
            _isActive = true;
            _pairingKey = RandomNumberGenerator.GetBytes(32);

            return new PairingSessionState(_expiresAtUtc, _pairingKey.ToArray());
        }
    }

    public void End()
    {
        lock (_gate)
        {
            CleanupExpired();
            _expiresAtUtc = DateTime.MinValue;
            _isActive = false;
            _pairingKey = null;
        }
    }

    public bool IsActive()
    {
        lock (_gate)
        {
            return CleanupExpired() && _isActive;
        }
    }

    public DateTime? GetExpiresAtUtc()
    {
        lock (_gate)
        {
            return CleanupExpired() && _isActive ? _expiresAtUtc : null;
        }
    }

    public bool TryGetTransportKey(out byte[] key)
    {
        lock (_gate)
        {
            if (!CleanupExpired() || !_isActive || _pairingKey == null)
            {
                key = [];
                return false;
            }

            key = _pairingKey.ToArray();
            return true;
        }
    }

    private bool CleanupExpired()
    {
        if (_expiresAtUtc > DateTime.UtcNow)
            return true;

        _expiresAtUtc = DateTime.MinValue;
        _isActive = false;
        _pairingKey = null;
        return false;
    }

    public sealed record PairingSessionState(DateTime ExpiresAtUtc, byte[] PairingKey);
}
