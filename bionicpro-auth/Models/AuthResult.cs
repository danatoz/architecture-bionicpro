namespace BionicPro.Auth.Models;

public class AuthResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string? RedirectUrl { get; set; }
}
