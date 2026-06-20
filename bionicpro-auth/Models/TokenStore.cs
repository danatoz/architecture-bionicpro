using System.Collections.Concurrent;

namespace BionicPro.Auth.Models;

public class TokenStore
{
    private readonly ConcurrentDictionary<string, SessionData> _sessions = new();
    private readonly ConcurrentDictionary<string, string> _sessionIdByCookie = new();

    public void Store(string cookieValue, SessionData session)
    {
        _sessions[cookieValue] = session;
        _sessionIdByCookie[cookieValue] = session.SessionId;
    }

    public SessionData? Get(string cookieValue)
    {
        return _sessions.TryGetValue(cookieValue, out var session) ? session : null;
    }

    public void RotateSession(string oldCookieValue, string newCookieValue, SessionData session)
    {
        Remove(oldCookieValue);
        Store(newCookieValue, session);
    }

    public void Remove(string cookieValue)
    {
        _sessions.TryRemove(cookieValue, out _);
        _sessionIdByCookie.TryRemove(cookieValue, out _);
    }

    public bool Exists(string cookieValue)
    {
        return _sessions.ContainsKey(cookieValue);
    }

    public void CleanupExpired()
    {
        var now = DateTime.UtcNow;
        foreach (var kvp in _sessions)
        {
            if (kvp.Value.SessionExpiresAt < now)
            {
                Remove(kvp.Key);
            }
        }
    }
}
