using System.ComponentModel.DataAnnotations;

namespace TaskForge.Api.Dtos;

public class RegisterRequest
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Invalid email address.")]
    [MaxLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
    [MaxLength(100)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Display name is required.")]
    [MaxLength(100)]
    public string DisplayName { get; set; } = string.Empty;
}

public class LoginRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Başarılı kayıt/giriş yanıtı.</summary>
public record AuthResponse(string Token, DateTime ExpiresAt, UserDto User);

/// <summary>Profil fotoğrafı güncelleme isteği. Null/boş → fotoğrafı kaldırır.</summary>
public class SetAvatarRequest
{
    /// <summary>Base64 data URL (data:image/png;base64,...). Maks ~300 KB ikili veri.</summary>
    public string? AvatarBase64 { get; set; }
}