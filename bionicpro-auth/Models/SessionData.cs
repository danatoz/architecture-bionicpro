namespace BionicPro.Auth.Models;

public class SessionData
{
    public string SessionId { get; set; } = string.Empty;
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public string IdToken { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime AccessTokenExpiresAt { get; set; }
    public DateTime SessionExpiresAt { get; set; }
    public string PkceCodeVerifier { get; set; } = string.Empty;
}
