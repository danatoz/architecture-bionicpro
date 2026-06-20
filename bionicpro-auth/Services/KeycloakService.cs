using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BionicPro.Auth.Models;

namespace BionicPro.Auth.Services;

public class KeycloakService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<KeycloakService> _logger;

    public KeycloakService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<KeycloakService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    public string GeneratePkceCodeVerifier()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public string GeneratePkceCodeChallenge(string codeVerifier)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(codeVerifier));
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public string GetAuthorizationUrl(string codeChallenge, string state, string redirectUri, string? idpHint = null)
    {
        var authority = _configuration["Keycloak:PublicAuthority"] ?? _configuration["Keycloak:Authority"];
        var clientId = _configuration["Keycloak:ClientId"];

        var url = $"{authority}/protocol/openid-connect/auth?" +
               $"client_id={clientId}&" +
               $"response_type=code&" +
               $"scope=openid profile email&" +
               $"redirect_uri={Uri.EscapeDataString(redirectUri)}&" +
               $"state={state}&" +
               $"code_challenge={codeChallenge}&" +
               $"code_challenge_method=S256";

        if (!string.IsNullOrEmpty(idpHint))
        {
            url += $"&kc_idp_hint={Uri.EscapeDataString(idpHint)}";
        }

        return url;
    }

    public string GetLogoutUrl(string redirectUri, string? idTokenHint = null)
    {
        var authority = _configuration["Keycloak:PublicAuthority"] ?? _configuration["Keycloak:Authority"];
        var clientId = _configuration["Keycloak:ClientId"];
        var url = $"{authority}/protocol/openid-connect/logout?" +
                  $"client_id={Uri.EscapeDataString(clientId)}" +
                  $"&redirect_uri={Uri.EscapeDataString(redirectUri)}";
        if (!string.IsNullOrEmpty(idTokenHint))
        {
            url += $"&id_token_hint={Uri.EscapeDataString(idTokenHint)}";
        }
        return url;
    }

    public async Task<TokenResponse?> ExchangeCodeForTokenAsync(
        string code, string codeVerifier, string redirectUri)
    {
        var authority = _configuration["Keycloak:Authority"];
        var clientId = _configuration["Keycloak:ClientId"];

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("grant_type", "authorization_code"),
            new KeyValuePair<string, string>("code", code),
            new KeyValuePair<string, string>("redirect_uri", redirectUri),
            new KeyValuePair<string, string>("client_id", clientId),
            new KeyValuePair<string, string>("code_verifier", codeVerifier),
        });

        return await SendTokenRequestAsync($"{authority}/protocol/openid-connect/token", content);
    }

    public async Task<TokenResponse?> RefreshTokenAsync(string refreshToken)
    {
        var authority = _configuration["Keycloak:Authority"];
        var clientId = _configuration["Keycloak:ClientId"];

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("grant_type", "refresh_token"),
            new KeyValuePair<string, string>("refresh_token", refreshToken),
            new KeyValuePair<string, string>("client_id", clientId),
        });

        return await SendTokenRequestAsync($"{authority}/protocol/openid-connect/token", content);
    }

    public async Task<UserInfoResponse?> GetUserInfoAsync(string accessToken)
    {
        var authority = _configuration["Keycloak:Authority"];

        var request = new HttpRequestMessage(HttpMethod.Get, $"{authority}/protocol/openid-connect/userinfo");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<UserInfoResponse>(json);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get user info");
            return null;
        }
    }

    private async Task<TokenResponse?> SendTokenRequestAsync(string url, FormUrlEncodedContent content)
    {
        try
        {
            var response = await _httpClient.PostAsync(url, content);
            var json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Token request failed: {Status} {Body}", response.StatusCode, json);
                return null;
            }

            return JsonSerializer.Deserialize<TokenResponse>(json);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to exchange code for token");
            return null;
        }
    }

    public async Task LogoutAsync(string refreshToken)
    {
        var authority = _configuration["Keycloak:Authority"];
        var clientId = _configuration["Keycloak:ClientId"];

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("client_id", clientId),
            new KeyValuePair<string, string>("refresh_token", refreshToken),
        });

        try
        {
            await _httpClient.PostAsync($"{authority}/protocol/openid-connect/logout", content);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Logout request failed");
        }
    }
}
