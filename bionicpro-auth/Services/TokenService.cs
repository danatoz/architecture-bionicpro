using System.Security.Cryptography;
using BionicPro.Auth.Models;

namespace BionicPro.Auth.Services;

public class TokenService
{
    private readonly TokenStore _tokenStore;
    private readonly KeycloakService _keycloakService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<TokenService> _logger;

    private static readonly RandomNumberGenerator Rng = RandomNumberGenerator.Create();

    public TokenService(
        TokenStore tokenStore,
        KeycloakService keycloakService,
        IConfiguration configuration,
        ILogger<TokenService> logger)
    {
        _tokenStore = tokenStore;
        _keycloakService = keycloakService;
        _configuration = configuration;
        _logger = logger;
    }

    public string GenerateSessionId()
    {
        var bytes = new byte[32];
        Rng.GetBytes(bytes);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public void StoreSession(string cookieValue, SessionData session)
    {
        _tokenStore.Store(cookieValue, session);
    }

    public SessionData CreateSession(
        TokenResponse tokenResponse,
        UserInfoResponse userInfo,
        string pkceVerifier)
    {
        var accessTokenLifetime = _configuration.GetValue<int>("Keycloak:AccessTokenLifetimeMinutes", 2);
        var sessionLifetime = _configuration.GetValue<int>("Keycloak:SessionLifetimeMinutes", 30);

        return new SessionData
        {
            SessionId = GenerateSessionId(),
            AccessToken = tokenResponse.AccessToken,
            RefreshToken = tokenResponse.RefreshToken,
            IdToken = tokenResponse.IdToken,
            Username = userInfo.PreferredUsername ?? "unknown",
            Email = userInfo.Email ?? "",
            Roles = userInfo.RealmRoles ?? new List<string>(),
            CreatedAt = DateTime.UtcNow,
            AccessTokenExpiresAt = DateTime.UtcNow.AddMinutes(accessTokenLifetime),
            SessionExpiresAt = DateTime.UtcNow.AddMinutes(sessionLifetime),
            PkceCodeVerifier = pkceVerifier,
        };
    }

    public SessionData? GetSession(string cookieValue)
    {
        var session = _tokenStore.Get(cookieValue);
        if (session == null) return null;

        if (session.SessionExpiresAt < DateTime.UtcNow)
        {
            _tokenStore.Remove(cookieValue);
            return null;
        }

        return session;
    }

    public async Task<SessionData?> RefreshAccessTokenAsync(string cookieValue)
    {
        var session = _tokenStore.Get(cookieValue);
        if (session == null) return null;

        if (session.SessionExpiresAt < DateTime.UtcNow)
        {
            _tokenStore.Remove(cookieValue);
            return null;
        }

        var tokenResponse = await _keycloakService.RefreshTokenAsync(session.RefreshToken);
        if (tokenResponse == null || string.IsNullOrEmpty(tokenResponse.AccessToken))
        {
            _logger.LogWarning("Failed to refresh token for user {User}", session.Username);
            _tokenStore.Remove(cookieValue);
            return null;
        }

        var accessTokenLifetime = _configuration.GetValue<int>("Keycloak:AccessTokenLifetimeMinutes", 2);

        session.AccessToken = tokenResponse.AccessToken;
        session.RefreshToken = tokenResponse.RefreshToken ?? session.RefreshToken;
        session.AccessTokenExpiresAt = DateTime.UtcNow.AddMinutes(accessTokenLifetime);

        _tokenStore.Store(cookieValue, session);

        return session;
    }

    public async Task<(SessionData session, string newCookieValue)?> RotateSessionAsync(string oldCookieValue)
    {
        var session = _tokenStore.Get(oldCookieValue);
        if (session == null) return null;

        if (session.SessionExpiresAt < DateTime.UtcNow)
        {
            _tokenStore.Remove(oldCookieValue);
            return null;
        }

        if (session.AccessTokenExpiresAt < DateTime.UtcNow)
        {
            var refreshed = await RefreshAccessTokenAsync(oldCookieValue);
            if (refreshed == null) return null;
            session = refreshed;
        }

        var newCookieValue = GenerateSessionId();
        var newSessionId = GenerateSessionId();

        var rotatedSession = new SessionData
        {
            SessionId = newSessionId,
            AccessToken = session.AccessToken,
            RefreshToken = session.RefreshToken,
            IdToken = session.IdToken,
            Username = session.Username,
            Email = session.Email,
            Roles = session.Roles,
            CreatedAt = session.CreatedAt,
            AccessTokenExpiresAt = session.AccessTokenExpiresAt,
            SessionExpiresAt = session.SessionExpiresAt,
            PkceCodeVerifier = session.PkceCodeVerifier,
        };

        _tokenStore.RotateSession(oldCookieValue, newCookieValue, rotatedSession);

        return (rotatedSession, newCookieValue);
    }

    public async Task RemoveSessionAsync(string cookieValue)
    {
        var session = _tokenStore.Get(cookieValue);
        if (session != null)
        {
            await _keycloakService.LogoutAsync(session.RefreshToken);
        }
        _tokenStore.Remove(cookieValue);
    }

    public void RemoveSessionLocal(string cookieValue)
    {
        _tokenStore.Remove(cookieValue);
    }
}
