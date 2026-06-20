using System.ComponentModel.DataAnnotations;

namespace BionicPro.Auth.Models;

public class YandexUserProfile
{
    [Key]
    public string Id { get; set; } = string.Empty;
    public string Login { get; set; } = string.Empty;
    public string? DefaultEmail { get; set; }
    public string? DisplayName { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public DateTime ConsentedAt { get; set; } = DateTime.UtcNow;
}
