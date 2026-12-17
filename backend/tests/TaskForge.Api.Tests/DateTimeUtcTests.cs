using System.Text.Json;

namespace TaskForge.Api.Tests;

/// <summary>
/// SQLite tarihleri metin olarak saklar; geri okununca DateTimeKind.Unspecified gelir ve JSON'da "Z" kaybolur.
/// Frontend bunu yerel saat sanar (Türkiye'de 3 saat kayma). Okunan tüm tarihler UTC olarak işaretlenmelidir.
/// </summary>
public class DateTimeUtcTests : ApiTestBase
{
    [Fact]
    public async Task TaskDates_ReadBackFromDatabase_AreSerializedAsUtc()
    {
        var (token, _) = await RegisterAsync("utc-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);
        var projectId = await CreateProjectAsync(token, wsId);
        var task = await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["title"] = "UTC check", ["dueDate"] = "2026-12-24T00:00:00Z" });

        var response = await SendAsync(HttpMethod.Get, $"/api/tasks/{task.Id}", token);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        var createdAt = doc.RootElement.GetProperty("createdAt").GetString();
        Assert.NotNull(createdAt);
        Assert.EndsWith("Z", createdAt);

        var dueDate = doc.RootElement.GetProperty("dueDate").GetString();
        Assert.Equal("2026-12-24T00:00:00Z", dueDate);
    }
}
