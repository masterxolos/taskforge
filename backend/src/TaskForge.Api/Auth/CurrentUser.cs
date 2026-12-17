using System.Security.Claims;

namespace TaskForge.Api.Auth;

/// <summary>JWT'den mevcut kullanıcı id'sini okur.</summary>
public static class CurrentUser
{
    public static int GetId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? principal.FindFirst("sub")?.Value;
        return int.TryParse(value, out var id) ? id : 0;
    }
}