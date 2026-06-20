using System.Collections.Concurrent;

namespace BionicPro.Auth.Models;

public class PendingConsent
{
    public string YandexId { get; set; } = string.Empty;
    public string Login { get; set; } = string.Empty;
    public string? DefaultEmail { get; set; }
    public string? DisplayName { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string AccessToken { get; set; } = string.Empty;
    public int ExpiresIn { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class ConsentStore
{
    private readonly ConcurrentDictionary<string, PendingConsent> _pending = new();
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);

    public string Store(PendingConsent consent)
    {
        var token = Guid.NewGuid().ToString("N");
        _pending[token] = consent;
        return token;
    }

    public PendingConsent? Consume(string token)
    {
        if (_pending.TryRemove(token, out var consent))
        {
            if (DateTime.UtcNow - consent.CreatedAt < Ttl)
                return consent;
        }
        return null;
    }

    public void Cleanup()
    {
        var cutoff = DateTime.UtcNow - Ttl;
        foreach (var kvp in _pending)
        {
            if (kvp.Value.CreatedAt < cutoff)
                _pending.TryRemove(kvp.Key, out _);
        }
    }
}
