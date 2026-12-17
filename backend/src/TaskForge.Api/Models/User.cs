namespace TaskForge.Api.Models;

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Profil fotoğrafı — base64 data URL (data:image/...); null → foto yok.</summary>
    public string? Avatar { get; set; }
}