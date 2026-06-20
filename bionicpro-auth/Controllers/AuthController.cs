using BionicPro.Auth.Models;
using BionicPro.Auth.Services;
using Microsoft.AspNetCore.Mvc;

namespace BionicPro.Auth.Controllers;

[ApiController]
public class AuthController : ControllerBase
{
    private readonly KeycloakService _keycloakService;
    private readonly YandexService _yandexService;
    private readonly TokenService _tokenService;
    private readonly ConsentStore _consentStore;
    private readonly AuthDbContext _dbContext;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        KeycloakService keycloakService,
        YandexService yandexService,
        TokenService tokenService,
        ConsentStore consentStore,
        AuthDbContext dbContext,
        IConfiguration configuration,
        ILogger<AuthController> logger)
    {
        _keycloakService = keycloakService;
        _yandexService = yandexService;
        _tokenService = tokenService;
        _consentStore = consentStore;
        _dbContext = dbContext;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet("/auth/login")]
    public IActionResult Login([FromQuery] string? idp = null)
    {
        var codeVerifier = _keycloakService.GeneratePkceCodeVerifier();
        var codeChallenge = _keycloakService.GeneratePkceCodeChallenge(codeVerifier);
        var state = _tokenService.GenerateSessionId();
        var redirectUri = $"{Request.Scheme}://{Request.Host}/auth/callback";

        Response.Cookies.Append("pkce_verifier", codeVerifier, GetSessionCookieOptions(5));
        Response.Cookies.Append("oauth_state", state, GetSessionCookieOptions(5));

        var authUrl = _keycloakService.GetAuthorizationUrl(codeChallenge, state, redirectUri, idp);
        return Redirect(authUrl);
    }

    [HttpGet("/auth/callback")]
    public async Task<IActionResult> Callback(
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromQuery] string? error)
    {
        if (!string.IsNullOrEmpty(error))
        {
            _logger.LogError("OAuth error: {Error}", error);
            return Redirect($"{GetFrontendUrl()}/login?error={error}");
        }

        if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state))
        {
            return BadRequest("Missing code or state");
        }

        var storedState = Request.Cookies["oauth_state"];
        if (string.IsNullOrEmpty(storedState) || storedState != state)
        {
            return BadRequest("State mismatch - possible CSRF attack");
        }

        var codeVerifier = Request.Cookies["pkce_verifier"];
        if (string.IsNullOrEmpty(codeVerifier))
        {
            return BadRequest("Missing PKCE verifier");
        }

        var redirectUri = $"{Request.Scheme}://{Request.Host}/auth/callback";

        var tokenResponse = await _keycloakService.ExchangeCodeForTokenAsync(code, codeVerifier, redirectUri);
        if (tokenResponse == null || string.IsNullOrEmpty(tokenResponse.AccessToken))
        {
            return BadRequest("Failed to exchange code for token");
        }

        var userInfo = await _keycloakService.GetUserInfoAsync(tokenResponse.AccessToken);
        if (userInfo == null)
        {
            return BadRequest("Failed to get user info");
        }

        var session = _tokenService.CreateSession(tokenResponse, userInfo, codeVerifier);
        var cookieValue = _tokenService.GenerateSessionId();

        _tokenService.StoreSession(cookieValue, session);

        var cookieName = _configuration.GetValue<string>("Cookie:Name") ?? "bionicpro.session";

        Response.Cookies.Append(cookieName, cookieValue, GetSessionCookieOptions(30));

        _logger.LogInformation("User {User} authenticated successfully. Session: {Session}",
            userInfo.PreferredUsername, session.SessionId);

        return Redirect(GetFrontendUrl());
    }

    [HttpPost("/auth/logout")]
    public async Task<IActionResult> Logout()
    {
        var cookieName = _configuration.GetValue<string>("Cookie:Name") ?? "bionicpro.session";
        var cookieValue = Request.Cookies[cookieName];

        string? idTokenHint = null;

        if (!string.IsNullOrEmpty(cookieValue))
        {
            var session = _tokenService.GetSession(cookieValue);
            if (session != null)
            {
                idTokenHint = session.IdToken;
            }
            _tokenService.RemoveSessionLocal(cookieValue);
        }

        Response.Cookies.Delete(cookieName, GetSessionCookieOptions(0));

        var logoutUrl = _keycloakService.GetLogoutUrl(GetFrontendUrl(), idTokenHint);

        return Ok(new { redirectUrl = logoutUrl });
    }

    [HttpGet("/auth/me")]
    public async Task<IActionResult> Me()
    {
        var cookieName = _configuration.GetValue<string>("Cookie:Name") ?? "bionicpro.session";
        var cookieValue = Request.Cookies[cookieName];

        if (string.IsNullOrEmpty(cookieValue))
        {
            return Unauthorized(new { error = "Not authenticated" });
        }

        var session = _tokenService.GetSession(cookieValue);
        if (session == null)
        {
            return Unauthorized(new { error = "Session expired" });
        }

        if (session.AccessTokenExpiresAt < DateTime.UtcNow)
        {
            var refreshed = await _tokenService.RefreshAccessTokenAsync(cookieValue);
            if (refreshed == null)
            {
                return Unauthorized(new { error = "Session expired" });
            }
            session = refreshed;
        }

        var rotated = await _tokenService.RotateSessionAsync(cookieValue);
        if (rotated == null)
        {
            return Unauthorized(new { error = "Session expired" });
        }

        Response.Cookies.Append(cookieName, rotated.Value.newCookieValue, GetSessionCookieOptions(30));

        return Ok(new
        {
            username = session.Username,
            email = session.Email,
            roles = session.Roles,
            sessionId = session.SessionId,
        });
    }

    [HttpGet("/auth/validate")]
    public IActionResult Validate()
    {
        var cookieName = _configuration.GetValue<string>("Cookie:Name") ?? "bionicpro.session";
        var cookieValue = Request.Cookies[cookieName];

        if (string.IsNullOrEmpty(cookieValue))
        {
            return Unauthorized(new { error = "Not authenticated" });
        }

        var session = _tokenService.GetSession(cookieValue);
        if (session == null)
        {
            return Unauthorized(new { error = "Session expired" });
        }

        return Ok(new
        {
            username = session.Username,
            email = session.Email,
            roles = session.Roles,
            sub = session.SessionId,
        });
    }

    [HttpGet("/auth/yandex-login")]
    public IActionResult YandexLogin()
    {
        var state = _tokenService.GenerateSessionId();
        var redirectUri = $"{Request.Scheme}://{Request.Host}/auth/yandex-callback";

        Response.Cookies.Append("yandex_oauth_state", state, GetSessionCookieOptions(5));

        var authUrl = _yandexService.GetAuthorizationUrl(state, redirectUri);
        return Redirect(authUrl);
    }

    [HttpGet("/auth/yandex-callback")]
    public async Task<IActionResult> YandexCallback(
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromQuery] string? error)
    {
        if (!string.IsNullOrEmpty(error))
        {
            _logger.LogError("Yandex OAuth error: {Error}", error);
            return Redirect($"{GetFrontendUrl()}/login?error={error}");
        }

        if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state))
        {
            return BadRequest("Missing code or state");
        }

        var storedState = Request.Cookies["yandex_oauth_state"];
        if (string.IsNullOrEmpty(storedState) || storedState != state)
        {
            return BadRequest("State mismatch - possible CSRF attack");
        }

        var redirectUri = $"{Request.Scheme}://{Request.Host}/auth/yandex-callback";

        var tokenResponse = await _yandexService.ExchangeCodeForTokenAsync(code, redirectUri);
        if (tokenResponse == null || string.IsNullOrEmpty(tokenResponse.AccessToken))
        {
            return BadRequest("Failed to exchange code for token");
        }

        var userInfo = await _yandexService.GetUserInfoAsync(tokenResponse.AccessToken);
        if (userInfo == null)
        {
            return BadRequest("Failed to get user info");
        }

        var consentToken = _consentStore.Store(new PendingConsent
        {
            YandexId = userInfo.Id,
            Login = userInfo.Login,
            DefaultEmail = userInfo.DefaultEmail,
            DisplayName = userInfo.DisplayName,
            FirstName = userInfo.FirstName,
            LastName = userInfo.LastName,
            AccessToken = tokenResponse.AccessToken,
            ExpiresIn = tokenResponse.ExpiresIn,
        });

        var consentUrl = $"{Request.Scheme}://{Request.Host}/auth/yandex-consent?token={consentToken}";

        _logger.LogInformation("Yandex user {User} waiting for consent. Token: {ConsentToken}",
            userInfo.Login, consentToken);

        return Redirect(consentUrl);
    }

    [HttpGet("/auth/yandex-consent")]
    public IActionResult YandexConsent([FromQuery] string token)
    {
        var pending = _consentStore.Consume(token);
        if (pending == null)
            return BadRequest("Consent token expired or invalid");

        var consentToken = _consentStore.Store(pending);

        var emailRow = pending.DefaultEmail != null
            ? $"<p><strong>Email:</strong> {HtmlEncode(pending.DefaultEmail)}</p>" : "";
        var displayNameRow = pending.DisplayName != null
            ? $"<p><strong>Отображаемое имя:</strong> {HtmlEncode(pending.DisplayName)}</p>" : "";
        var firstNameRow = pending.FirstName != null
            ? $"<p><strong>Имя:</strong> {HtmlEncode(pending.FirstName)}</p>" : "";
        var lastNameRow = pending.LastName != null
            ? $"<p><strong>Фамилия:</strong> {HtmlEncode(pending.LastName)}</p>" : "";

        var html = $@"<!DOCTYPE html>
<html lang=""ru"">
<head><meta charset=""UTF-8""><title>Разрешение на использование данных</title>
<style>
  body {{ font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; display: flex; justify-content: center; align-items: center; min-height: 100vh; margin: 0; background: #f5f5f5; }}
  .card {{ background: white; border-radius: 12px; padding: 40px; box-shadow: 0 2px 12px rgba(0,0,0,0.1); max-width: 420px; width: 100%; text-align: center; }}
  h2 {{ margin-top: 0; color: #333; }}
  .profile {{ background: #f9f9f9; border-radius: 8px; padding: 16px; margin: 20px 0; text-align: left; }}
  .profile p {{ margin: 6px 0; color: #555; font-size: 14px; }}
  .profile strong {{ color: #333; }}
  .btn-group {{ display: flex; gap: 12px; }}
  .btn {{ flex: 1; padding: 12px; border: none; border-radius: 8px; font-size: 16px; cursor: pointer; font-weight: 600; }}
  .btn-allow {{ background: #ffcc00; color: #333; }}
  .btn-deny {{ background: #e0e0e0; color: #666; }}
  .btn-allow:hover {{ background: #f0c000; }}
  .btn-deny:hover {{ background: #d0d0d0; }}
  .note {{ font-size: 12px; color: #999; margin-top: 16px; }}
</style>
</head>
<body>
<div class=""card"">
  <h2>BionicPRO запрашивает доступ</h2>
  <p style=""color:#666;font-size:14px;"">Сервис протезирования хочет использовать следующие данные вашего аккаунта Яндекс:</p>
  <div class=""profile"">
    <p><strong>Логин:</strong> {HtmlEncode(pending.Login)}</p>
    {emailRow}
    {displayNameRow}
    {firstNameRow}
    {lastNameRow}
  </div>
  <form method=""post"" action=""/auth/yandex-consent/allow"">
    <input type=""hidden"" name=""token"" value=""{consentToken}"" />
    <div class=""btn-group"">
      <button type=""submit"" class=""btn btn-allow"">Разрешить</button>
      <button type=""button"" class=""btn btn-deny"" onclick=""window.location.href='/auth/yandex-consent/deny?token={consentToken}'"">Отклонить</button>
    </div>
  </form>
  <p class=""note"">Вы можете отозвать разрешение в любой момент через настройки аккаунта.</p>
</div>
</body>
</html>";

        return Content(html, "text/html; charset=utf-8");
    }

    private static string HtmlEncode(string value) => System.Net.WebUtility.HtmlEncode(value);

    [HttpPost("/auth/yandex-consent/allow")]
    public async Task<IActionResult> YandexConsentAllow([FromForm] string token)
    {
        var pending = _consentStore.Consume(token);
        if (pending == null)
            return BadRequest("Consent token expired or invalid");

        var existing = await _dbContext.YandexUserProfiles.FindAsync(pending.YandexId);
        if (existing == null)
        {
            _dbContext.YandexUserProfiles.Add(new YandexUserProfile
            {
                Id = pending.YandexId,
                Login = pending.Login,
                DefaultEmail = pending.DefaultEmail,
                DisplayName = pending.DisplayName,
                FirstName = pending.FirstName,
                LastName = pending.LastName,
                ConsentedAt = DateTime.UtcNow,
            });
        }
        else
        {
            existing.Login = pending.Login;
            existing.DefaultEmail = pending.DefaultEmail;
            existing.DisplayName = pending.DisplayName;
            existing.FirstName = pending.FirstName;
            existing.LastName = pending.LastName;
            existing.ConsentedAt = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync();

        var sessionId = _tokenService.GenerateSessionId();
        var session = new SessionData
        {
            SessionId = sessionId,
            AccessToken = pending.AccessToken,
            AccessTokenExpiresAt = DateTime.UtcNow.AddSeconds(pending.ExpiresIn),
            SessionExpiresAt = DateTime.UtcNow.AddMinutes(30),
            Username = pending.Login,
            Email = pending.DefaultEmail ?? "",
            CreatedAt = DateTime.UtcNow,
        };

        var cookieName = _configuration.GetValue<string>("Cookie:Name") ?? "bionicpro.session";
        _tokenService.StoreSession(sessionId, session);
        Response.Cookies.Append(cookieName, sessionId, GetSessionCookieOptions(30));

        _logger.LogInformation("Yandex user {User} consented and authenticated. Profile saved to DB.",
            pending.Login);

        return Redirect(GetFrontendUrl());
    }

    [HttpGet("/auth/yandex-consent/deny")]
    public IActionResult YandexConsentDeny([FromQuery] string token)
    {
        _consentStore.Consume(token);
        return Redirect(GetFrontendUrl());
    }

    [HttpGet("/auth/status")]
    public IActionResult Status()
    {
        var cookieName = _configuration.GetValue<string>("Cookie:Name") ?? "bionicpro.session";
        var cookieValue = Request.Cookies[cookieName];

        if (string.IsNullOrEmpty(cookieValue))
        {
            return Ok(new { authenticated = false });
        }

        var session = _tokenService.GetSession(cookieValue);
        if (session == null)
        {
            return Ok(new { authenticated = false });
        }

        return Ok(new
        {
            authenticated = true,
            username = session.Username,
        });
    }

    private CookieOptions GetSessionCookieOptions(int maxAgeMinutes)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = _configuration.GetValue<bool>("Cookie:Secure", false),
            SameSite = SameSiteMode.Lax,
            MaxAge = TimeSpan.FromMinutes(maxAgeMinutes),
            Path = "/",
        };
    }

    private string GetFrontendUrl()
    {
        return _configuration.GetValue<string>("FrontendUrl") ?? "http://localhost:3000";
    }
}
