using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Dashboard.Core;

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

    /// <summary>Raised after every token has been revoked.</summary>
    public event Action? Revoked;

    public Pairing(string folder, TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        _path = Path.Combine(folder, "devices.json");
        try
        {
            _hashes = File.Exists(_path)
                ? JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(_path)) ?? []
                : [];
        }
        catch (JsonException e)
        {
            throw new SettingsException(
                $"Файл привязанных планшетов повреждён: {_path}\nУдали его и привяжи планшет заново.", e);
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
                if (--_attemptsLeft == 0) _code = null;
                return null;
            }
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var hash = Hash(token);
            Save([.. _hashes, hash]);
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
            Save([]);
            _hashes.Clear();
            _code = null;
        }
        Revoked?.Invoke();
    }

    private void Save(HashSet<string> hashes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(hashes));
        File.Move(temp, _path, overwrite: true);
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
