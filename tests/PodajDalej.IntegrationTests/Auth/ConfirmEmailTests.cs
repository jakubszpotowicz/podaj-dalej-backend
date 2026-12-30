using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using PodajDalej.Infrastructure.Identity;
using Xunit;

namespace PodajDalej.IntegrationTests.Auth;

public sealed class ConfirmEmailTests(ApiFixture api)
{
    private const string Url = "/api/v1/auth/confirm-email";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ConfirmEmail_ActivatesAccount()
    {
        const string email = "aktywny@example.com";
        var (userId, token) = await RegisterAsync(email);

        var response = await api.CreateClient().PostAsJsonAsync(Url, new { userId, token }, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(await IsConfirmedAsync(email));
    }

    [Fact]
    public async Task ConfirmEmail_RejectsTokenOfAnotherUser()
    {
        const string email = "ofiara@example.com";
        var (victimId, _) = await RegisterAsync(email);
        var (_, attackerToken) = await RegisterAsync("atakujacy@example.com");

        var response = await api.CreateClient().PostAsJsonAsync(
            Url, new { userId = victimId, token = attackerToken }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(await IsConfirmedAsync(email));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("to-nie-guid", "abc")]
    [InlineData("3f2b1c9e-0000-0000-0000-000000000000", "abc")]
    public async Task ConfirmEmail_RejectsBrokenLink(string? userId, string? token)
    {
        var response = await api.CreateClient().PostAsJsonAsync(Url, new { userId, token }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ConfirmEmail_RejectsChangedToken()
    {
        var (userId, _) = await RegisterAsync("zmieniony@example.com");

        var response = await api.CreateClient().PostAsJsonAsync(Url, new { userId, token = "a" }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<(string UserId, string Token)> RegisterAsync(string email)
    {
        var response = await api.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/register", new { username = "Test", email, password = "haslo123" }, Token);
        response.EnsureSuccessStatusCode();

        var link = ApiFixture.FindLink(await api.GetEmailHtmlAsync(email, Token));
        var query = QueryHelpers.ParseQuery(link.Query);
        return (query["userId"].ToString(), query["token"].ToString());
    }

    private async Task<bool> IsConfirmedAsync(string email)
    {
        using var scope = api.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return (await users.FindByEmailAsync(email))!.EmailConfirmed;
    }
}
