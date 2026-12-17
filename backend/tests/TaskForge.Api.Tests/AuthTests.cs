using System.Net;
using System.Net.Http.Json;
using TaskForge.Api.Dtos;

namespace TaskForge.Api.Tests;

public class AuthTests : ApiTestBase
{
    [Fact]
    public async Task Register_ValidRequest_Returns201WithTokenAndUser()
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/register",
            body: new { email = "new@taskforge.dev", password = "Passw0rd!", displayName = "New User" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Json);
        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth!.Token));
        Assert.True(auth.ExpiresAt > DateTime.UtcNow);
        Assert.Equal("new@taskforge.dev", auth.User.Email);
        Assert.Equal("New User", auth.User.DisplayName);

        // Üretilen token /me üzerinde geçerli olmalı
        var me = await SendAsync(HttpMethod.Get, "/api/auth/me", auth.Token);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var user = await me.Content.ReadFromJsonAsync<UserDto>(Json);
        Assert.Equal(auth.User.Id, user!.Id);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Returns409()
    {
        await RegisterAsync("dup@taskforge.dev");

        var response = await SendAsync(HttpMethod.Post, "/api/auth/register",
            body: new { email = "dup@taskforge.dev", password = "Passw0rd!", displayName = "Dup" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Register_InvalidEmail_Returns400ValidationError()
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/register",
            body: new { email = "not-an-email", password = "Passw0rd!", displayName = "X" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_ShortPassword_Returns400ValidationError()
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/register",
            body: new { email = "short@taskforge.dev", password = "abc", displayName = "X" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_ValidCredentials_Returns200WithToken()
    {
        await RegisterAsync("login@taskforge.dev");

        var response = await SendAsync(HttpMethod.Post, "/api/auth/login",
            body: new { email = "login@taskforge.dev", password = "Passw0rd!" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Json);
        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth!.Token));
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        await RegisterAsync("wrongpw@taskforge.dev");

        var response = await SendAsync(HttpMethod.Post, "/api/auth/login",
            body: new { email = "wrongpw@taskforge.dev", password = "WrongPassw0rd!" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_UnknownEmail_Returns401()
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/login",
            body: new { email = "ghost@taskforge.dev", password = "Passw0rd!" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401()
    {
        var response = await SendAsync(HttpMethod.Get, "/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithInvalidToken_Returns401()
    {
        var response = await SendAsync(HttpMethod.Get, "/api/auth/me", token: "this.is.not.a.jwt");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}