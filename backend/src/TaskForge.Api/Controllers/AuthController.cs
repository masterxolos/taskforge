using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TaskForge.Api.Auth;
using TaskForge.Api.Data;
using TaskForge.Api.Dtos;
using TaskForge.Api.Models;
using TaskForge.Api.Services;

namespace TaskForge.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private static readonly PasswordHasher<User> Hasher = new();

    private readonly AppDbContext _db;
    private readonly ITokenService _tokens;

    public AuthController(AppDbContext db, ITokenService tokens)
    {
        _db = db;
        _tokens = tokens;
    }

    /// <summary>Yeni kullanıcı kaydeder ve JWT döner.</summary>
    [HttpPost("register")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email))
            throw new ConflictException("A user with this email already exists.");

        var user = new User
        {
            Email = email,
            DisplayName = request.DisplayName.Trim(),
            PasswordHash = Hasher.HashPassword(null!, request.Password),
            CreatedAt = DateTime.UtcNow,
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, BuildAuthResponse(user));
    }

    /// <summary>Email + parola ile giriş; başarılıysa JWT döner.</summary>
    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (user is null ||
            Hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) != PasswordVerificationResult.Success)
        {
            throw new UnauthorizedAccessException("Invalid email or password.");
        }

        return BuildAuthResponse(user);
    }

    /// <summary>Geçerli JWT'ye ait kullanıcı bilgisi.</summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserDto>> Me()
    {
        var userId = CurrentUser.GetId(User);
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) throw new NotFoundException("User not found.");

        return Ok(ToDto(user));
    }

    /// <summary>Profil fotoğrafını ayarlar/kaldırır (base64 data URL; geçerli JWT sahibi için).</summary>
    [HttpPut("me/avatar")]
    [Authorize]
    public async Task<ActionResult<UserDto>> SetAvatar(SetAvatarRequest request)
    {
        var userId = CurrentUser.GetId(User);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) throw new NotFoundException("User not found.");

        var avatar = request.AvatarBase64?.Trim();
        if (!string.IsNullOrEmpty(avatar))
        {
            if (!avatar.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
                throw new BadRequestException("Avatar must be a base64 data URL starting with 'data:image/'.");
            // 2 MB ikili veri ≈ 2.8M karakter base64; SQLite metin kolonu + Kestrel gövde sınırı için güvenli sınır.
            // 2 MB binary → base64 data URL ≈ 2.8M chars (prefix + padding dahil).
            if (avatar.Length > 2_800_000)
                throw new BadRequestException("Avatar is too large (max 2 MB).");
        }

        user.Avatar = string.IsNullOrEmpty(avatar) ? null : avatar;
        await _db.SaveChangesAsync();

        return Ok(ToDto(user));
    }

    private static UserDto ToDto(User user) => new(user.Id, user.Email, user.DisplayName, user.Avatar);

    private AuthResponse BuildAuthResponse(User user)
    {
        var (token, expiresAt) = _tokens.CreateToken(user);
        return new AuthResponse(token, expiresAt, ToDto(user));
    }
}