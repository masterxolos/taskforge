namespace TaskForge.Api.Dtos;

/// <summary>Standart sayfalama zarfı.</summary>
public record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

/// <summary>Kullanıcı özet bilgisi.</summary>
public record UserDto(int Id, string Email, string DisplayName);