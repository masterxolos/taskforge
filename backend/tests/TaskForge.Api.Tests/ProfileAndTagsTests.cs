using System.Net;
using System.Net.Http.Json;
using TaskForge.Api.Dtos;

namespace TaskForge.Api.Tests;

/// <summary>Profil fotoğrafı (base64) ve etiket resolve uç noktası testleri.</summary>
public class ProfileAndTagsTests : ApiTestBase
{
    private const string PngDataUrl = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    // ---------- Profil fotoğrafı ----------

    [Fact]
    public async Task Avatar_Set_Persists_And_ReturnedInMe()
    {
        var (token, _) = await RegisterAsync("avatar@taskforge.dev");

        var put = await SendAsync(HttpMethod.Put, "/api/auth/me/avatar", token, new { avatarBase64 = PngDataUrl });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var updated = await put.Content.ReadFromJsonAsync<UserDto>(Json);
        Assert.NotNull(updated);
        Assert.Equal(PngDataUrl, updated!.Avatar);

        var me = await SendAsync(HttpMethod.Get, "/api/auth/me", token);
        var dto = await me.Content.ReadFromJsonAsync<UserDto>(Json);
        Assert.Equal(PngDataUrl, dto!.Avatar);
    }

    [Fact]
    public async Task Avatar_NonImageDataUrl_Rejected_400()
    {
        var (token, _) = await RegisterAsync("avatar-bad@taskforge.dev");

        var response = await SendAsync(HttpMethod.Put, "/api/auth/me/avatar", token, new { avatarBase64 = "hello-not-an-image" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Avatar_TooLarge_Rejected_400()
    {
        var (token, _) = await RegisterAsync("avatar-big@taskforge.dev");
        var huge = "data:image/png;base64," + new string('A', 2_800_001);

        var response = await SendAsync(HttpMethod.Put, "/api/auth/me/avatar", token, new { avatarBase64 = huge });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Avatar_Null_Removes_Photo()
    {
        var (token, _) = await RegisterAsync("avatar-remove@taskforge.dev");
        await SendAsync(HttpMethod.Put, "/api/auth/me/avatar", token, new { avatarBase64 = PngDataUrl });

        var put = await SendAsync(HttpMethod.Put, "/api/auth/me/avatar", token, new { avatarBase64 = (string?)null });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var updated = await put.Content.ReadFromJsonAsync<UserDto>(Json);
        Assert.Null(updated!.Avatar);
    }

    [Fact]
    public async Task Avatar_Requires_Auth()
    {
        var response = await SendAsync(HttpMethod.Put, "/api/auth/me/avatar", body: new { avatarBase64 = PngDataUrl });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- Etiket resolve ----------

    [Fact]
    public async Task ResolveTags_CreatesMissing_And_ReusesExisting()
    {
        var (token, _) = await RegisterAsync("tags-resolve@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);

        var created = await SendAsync(HttpMethod.Post, "/api/tags", token, new { workspaceId = wsId, name = "bug" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var bugTag = await created.Content.ReadFromJsonAsync<TagDto>(Json);

        var resolve = await SendAsync(HttpMethod.Post, "/api/tags/resolve", token,
            new { workspaceId = wsId, names = new[] { "bug", "feature" } });
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        var resolved = await resolve.Content.ReadFromJsonAsync<List<TagDto>>(Json);
        Assert.NotNull(resolved);
        Assert.Equal(2, resolved!.Count);
        Assert.Contains(resolved, t => t.Id == bugTag!.Id && t.Name == "bug");
        Assert.Contains(resolved, t => t.Name == "feature" && t.Id != bugTag.Id);

        // Tekrar çağrısı aynı id'leri dönmeli (idempotent), yeni kopya oluşturmamalı.
        var again = await SendAsync(HttpMethod.Post, "/api/tags/resolve", token,
            new { workspaceId = wsId, names = new[] { "bug", "feature" } });
        var resolvedAgain = await again.Content.ReadFromJsonAsync<List<TagDto>>(Json);
        Assert.Equal(resolved!.Select(t => t.Id).OrderBy(i => i), resolvedAgain!.Select(t => t.Id).OrderBy(i => i));

        var list = await SendAsync(HttpMethod.Get, $"/api/tags?workspaceId={wsId}", token);
        var allTags = await list.Content.ReadFromJsonAsync<List<TagDto>>(Json);
        Assert.Equal(2, allTags!.Count);
    }

    [Fact]
    public async Task ResolveTags_IsCaseInsensitive_And_Trims()
    {
        var (token, _) = await RegisterAsync("tags-case@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);
        await SendAsync(HttpMethod.Post, "/api/tags", token, new { workspaceId = wsId, name = "Bug" });

        var resolve = await SendAsync(HttpMethod.Post, "/api/tags/resolve", token,
            new { workspaceId = wsId, names = new[] { "  bug ", "BUG" } });
        var resolved = await resolve.Content.ReadFromJsonAsync<List<TagDto>>(Json);
        Assert.Single(resolved!);
        Assert.Equal("Bug", resolved![0].Name);
    }

    [Fact]
    public async Task ResolveTags_RequiresWriteRole()
    {
        var (adminToken, _) = await RegisterAsync("tags-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(adminToken);
        var (viewerToken, viewerId) = await RegisterAsync("tags-viewer@taskforge.dev");
        await AddMemberAsync(adminToken, wsId, "tags-viewer@taskforge.dev", "Viewer");

        var response = await SendAsync(HttpMethod.Post, "/api/tags/resolve", viewerToken,
            new { workspaceId = wsId, names = new[] { "x" } });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateTag_DuplicateCheck_IsCaseInsensitive_ForNonAsciiLetters()
    {
        var (token, _) = await RegisterAsync("tags-unicode@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);

        var first = await SendAsync(HttpMethod.Post, "/api/tags", token, new { workspaceId = wsId, name = "Önemli" });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await SendAsync(HttpMethod.Post, "/api/tags", token, new { workspaceId = wsId, name = "önemli" });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);

        var resolve = await SendAsync(HttpMethod.Post, "/api/tags/resolve", token,
            new { workspaceId = wsId, names = new[] { "ÖNEMLİ" } });
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        var resolved = await resolve.Content.ReadFromJsonAsync<List<TagDto>>(Json);
        Assert.Single(resolved!);
        Assert.Equal("Önemli", resolved![0].Name);
    }
}
