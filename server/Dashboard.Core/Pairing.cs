using System.Security.Cryptography;
using System.Text;

namespace Dashboard.Core;

public enum CodeState
{
    /// <summary>There is no code, or it expired or was used.</summary>
    None,
    Active,
    /// <summary>Too many wrong attempts. Only a person at the PC may ask for another code, or guessing would never end.</summary>
    Blocked,
}

/// <summary>One-time pairing codes and the tokens they are exchanged for. Only token hashes reach the disk.</summary>
public sealed class Pairing
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);
    private const int MaxAttempts = 5;

    private readonly Lock _gate = new();
    private readonly TimeProvider _time;
    private readonly string _path;
    private readonly HashSet<string> _hashes;
    private string? _code;
    private DateTimeOffset _expires;
    private int _attemptsLeft;
    private bool _blocked;

    /// <summary>Raised after every token has been revoked.</summary>
    public event Action? Revoked;

    public Pairing(string folder, TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        _path = Path.Combine(folder, "devices.json");
        _hashes = DataFile.Read<HashSet<string>>(_path, "Удали его и привяжи планшет заново.") ?? [];
    }

    public CodeState State
    {
        get
        {
            lock (_gate)
            {
                if (_blocked) return CodeState.Blocked;
                return _code is not null && _time.GetUtcNow() < _expires ? CodeState.Active : CodeState.None;
            }
        }
    }

    /// <summary>Creates a new code; the previous one stops working.</summary>
    public string NewCode()
    {
        lock (_gate)
        {
            _code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
            _expires = _time.GetUtcNow() + CodeLifetime;
            _attemptsLeft = MaxAttempts;
            _blocked = false;
            return _code;
        }
    }

    /// <summary>Exchanges a valid code for a token, or returns null.</summary>
    public string? Redeem(string? code)
    {
        lock (_gate)
        {
            if (_code is null || _time.GetUtcNow() >= _expires) return null;
            if (code != _code)
            {
                if (--_attemptsLeft == 0)
                {
                    _code = null;
                    _blocked = true;
                }
                return null;
            }
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var hash = Hash(token);
            DataFile.Write(_path, _hashes.Append(hash));
            _hashes.Add(hash);
            _code = null;
            return token;
        }
    }

    public bool IsPaired(string token)
    {
        lock (_gate) return _hashes.Contains(Hash(token));
    }

    public void RevokeAll()
    {
        lock (_gate)
        {
            DataFile.Write(_path, Array.Empty<string>());
            _hashes.Clear();
            _code = null;
        }
        Revoked?.Invoke();
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
