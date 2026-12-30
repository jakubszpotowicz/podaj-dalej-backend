using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using PodajDalej.Infrastructure.Identity;
using PodajDalej.Infrastructure.Persistence;
using Xunit;

namespace PodajDalej.IntegrationTests.Auth;

public sealed class SessionTests(ApiFixture api)
{
    private const string BaseUrl = "/api/v1/auth";
    private const string Password = "haslo123";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Cookies are sent by hand, so that a test can also send an old one.
    private readonly HttpClient _client = api.CreateClient(
        new WebApplicationFactoryClientOptions { HandleCookies = false });

    [Fact]
    public async Task Login_ReturnsUserAndTokens()
    {
        const string email = "logowanie@example.com";
        var userId = await api.CreateActiveUserAsync(email, Token);

        var response = await LoginAsync(email, Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal(userId, body.GetProperty("user").GetProperty("id").GetString());
        Assert.Equal(email, body.GetProperty("user").GetProperty("email").GetString());
        Assert.Equal("Test", body.GetProperty("user").GetProperty("username").GetString());

        var jwt = new JsonWebToken(body.GetProperty("accessToken").GetString());
        Assert.Equal(userId, jwt.Subject);
        Assert.Equal(TimeSpan.FromMinutes(15), jwt.ValidTo - jwt.ValidFrom);

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie")).ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
    }

    [Fact]
    public async Task Login_StoresOnlyHashOfRefreshToken()
    {
        const string email = "hash@example.com";
        await api.CreateActiveUserAsync(email, Token);

        var refreshToken = GetRefreshToken(await LoginAsync(email, Password));

        using var scope = api.Services.CreateScope();
        var hashes = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().RefreshTokens
            .Where(token => token.User.Email == email)
            .Select(token => token.TokenHash)
            .ToListAsync(Token);
        Assert.NotEqual(refreshToken, Assert.Single(hashes));
    }

    [Theory]
    [InlineData("zle-haslo@example.com", "inne-haslo")]
    [InlineData("nie-ma-takiego@example.com", Password)]
    public async Task Login_GivesSameAnswerForWrongEmailAndPassword(string email, string password)
    {
        if (email.StartsWith("zle-haslo"))
        {
            await api.CreateActiveUserAsync(email, Token);
        }

        var response = await LoginAsync(email, password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Nieprawidłowy adres e-mail lub hasło.", await GetTitleAsync(response));
    }

    [Fact]
    public async Task Login_RejectsUnconfirmedEmail()
    {
        const string email = "niepotwierdzony@example.com";
        await api.RegisterAsync(email, Token);

        var response = await LoginAsync(email, Password);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.StartsWith("Najpierw potwierdź", await GetTitleAsync(response));
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Login_LocksAccountFor15MinutesAfterFiveFailures()
    {
        const string email = "blokada@example.com";
        await api.CreateActiveUserAsync(email, Token);

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(email, "zle")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await LoginAsync(email, "zle")).StatusCode);

        // Even the correct password does not work now.
        Assert.Equal(HttpStatusCode.Forbidden, (await LoginAsync(email, Password)).StatusCode);

        using var scope = api.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await users.FindByEmailAsync(email))!;
        var minutesLeft = (user.LockoutEnd!.Value - DateTimeOffset.UtcNow).TotalMinutes;
        Assert.InRange(minutesLeft, 14, 15);

        // Move the end of the lock to the past instead of waiting 15 minutes.
        await users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddSeconds(-1));
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, Password)).StatusCode);
    }

    [Fact]
    public async Task Refresh_ReplacesTokenAndRejectsOldOne()
    {
        const string email = "odswiezanie@example.com";
        await api.CreateActiveUserAsync(email, Token);
        var oldToken = GetRefreshToken(await LoginAsync(email, Password));

        var response = await SendWithCookieAsync("refresh", oldToken);
        var newToken = GetRefreshToken(response);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await GetMeAsync(body.GetProperty("accessToken").GetString())).StatusCode);
        Assert.NotEqual(oldToken, newToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendWithCookieAsync("refresh", oldToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendWithCookieAsync("refresh", newToken)).StatusCode);
    }

    [Fact]
    public async Task Refresh_RejectsExpiredToken()
    {
        const string email = "wygasly@example.com";
        await api.CreateActiveUserAsync(email, Token);
        var refreshToken = GetRefreshToken(await LoginAsync(email, Password));

        using var scope = api.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().RefreshTokens
            .Where(token => token.User.Email == email)
            .ExecuteUpdateAsync(
                row => row.SetProperty(token => token.ExpiresAtUtc, DateTimeOffset.UtcNow.AddSeconds(-1)), Token);

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendWithCookieAsync("refresh", refreshToken)).StatusCode);
    }

    [Fact]
    public async Task Refresh_RejectsMissingCookie()
    {
        var response = await _client.PostAsync($"{BaseUrl}/refresh", null, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_InvalidatesOnlyThisSession()
    {
        const string email = "wylogowanie@example.com";
        await api.CreateActiveUserAsync(email, Token);
        var phone = GetRefreshToken(await LoginAsync(email, Password));
        var laptop = GetRefreshToken(await LoginAsync(email, Password));

        var response = await SendWithCookieAsync("logout", phone);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("", GetRefreshToken(response));
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendWithCookieAsync("refresh", phone)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendWithCookieAsync("refresh", laptop)).StatusCode);
    }

    [Fact]
    public async Task Me_RequiresValidAccessToken()
    {
        const string email = "ja@example.com";
        await api.CreateActiveUserAsync(email, Token);
        var login = await (await LoginAsync(email, Password)).Content.ReadFromJsonAsync<JsonElement>(Token);
        var accessToken = login.GetProperty("accessToken").GetString()!;

        var response = await GetMeAsync(accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var user = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal(email, user.GetProperty("email").GetString());

        // Change the middle of the signature.
        var position = accessToken.LastIndexOf('.') + 10;
        var changed = accessToken[..position] + (accessToken[position] == 'A' ? 'B' : 'A') + accessToken[(position + 1)..];
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetMeAsync(changed)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetMeAsync(null)).StatusCode);
    }

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _client.PostAsJsonAsync($"{BaseUrl}/login", new { email, password }, Token);

    private Task<HttpResponseMessage> SendWithCookieAsync(string action, string refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/{action}");
        request.Headers.Add("Cookie", $"refreshToken={refreshToken}");
        return _client.SendAsync(request, Token);
    }

    private Task<HttpResponseMessage> GetMeAsync(string? accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/me");
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }
        return _client.SendAsync(request, Token);
    }

    private static string GetRefreshToken(HttpResponseMessage response)
    {
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        return cookie.Split(';')[0]["refreshToken=".Length..];
    }

    private static async Task<string?> GetTitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("title").GetString();
}
