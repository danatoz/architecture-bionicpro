using System.Net.Http.Headers;
using System.Text.Json;
using BionicPro.Auth.Models;

namespace BionicPro.Auth.Services;

public class YandexService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<YandexService> _logger;

    public YandexService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<YandexService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    public string GetAuthorizationUrl(string state, string redirectUri)
    {
        var clientId = _configuration["Yandex:ClientId"];
        var scope = _configuration["Yandex:Scope"] ?? "login:email login:info";
        var authorizationUrl = _configuration["Yandex:AuthorizationUrl"];

        return $"{authorizationUrl}?" +
               $"response_type=code&" +
               $"client_id={clientId}&" +
               $"redirect_uri={Uri.EscapeDataString(redirectUri)}&" +
               $"scope={Uri.EscapeDataString(scope)}&" +
               $"state={state}";
    }

    public async Task<YandexTokenResponse?> ExchangeCodeForTokenAsync(string code, string redirectUri)
    {
        var tokenUrl = _configuration["Yandex:TokenUrl"];
        var clientId = _configuration["Yandex:ClientId"];
        var clientSecret = _configuration["Yandex:ClientSecret"];

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("grant_type", "authorization_code"),
            new KeyValuePair<string, string>("code", code),
            new KeyValuePair<string, string>("client_id", clientId!),
            new KeyValuePair<string, string>("client_secret", clientSecret!),
            new KeyValuePair<string, string>("redirect_uri", redirectUri),
        });

        try
        {
            var response = await _httpClient.PostAsync(tokenUrl, content);
            var json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Yandex token exchange failed: {Status} {Body}", response.StatusCode, json);
                return null;
            }

            return JsonSerializer.Deserialize<YandexTokenResponse>(json);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Yandex token exchange failed");
            return null;
        }
    }

    public async Task<YandexUserInfo?> GetUserInfoAsync(string accessToken)
    {
        var userInfoUrl = _configuration["Yandex:UserInfoUrl"];

        var request = new HttpRequestMessage(HttpMethod.Get, $"{userInfoUrl}?format=json");
        request.Headers.Authorization = new AuthenticationHeaderValue("OAuth", accessToken);

        try
        {
            var response = await _httpClient.SendAsync(request);
            var json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Yandex userinfo failed: {Status} {Body}", response.StatusCode, json);
                return null;
            }

            return JsonSerializer.Deserialize<YandexUserInfo>(json);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Yandex userinfo failed");
            return null;
        }
    }
}

public class YandexTokenResponse
{
    [System.Text.Json.Serialization.JsonPropertyName("access_token")]
    public string AccessToken { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("expires_in")]
    public int ExpiresIn { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("token_type")]
    public string TokenType { get; set; } = string.Empty;
}

public class YandexUserInfo
{
    [System.Text.Json.Serialization.JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("login")]
    public string Login { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("default_email")]
    public string? DefaultEmail { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("display_name")]
    public string? DisplayName { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("first_name")]
    public string? FirstName { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("last_name")]
    public string? LastName { get; set; }
}
