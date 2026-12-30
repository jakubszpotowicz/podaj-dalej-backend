using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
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
        var (userId, token) = await api.RegisterAsync(email, Token);

        var response = await api.CreateClient().PostAsJsonAsync(Url, new { userId, token }, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(await IsConfirmedAsync(email));
    }

    [Fact]
    public async Task ConfirmEmail_RejectsTokenOfAnotherUser()
    {
        const string email = "ofiara@example.com";
        var (victimId, _) = await api.RegisterAsync(email, Token);
        var (_, attackerToken) = await api.RegisterAsync("atakujacy@example.com", Token);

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
        var (userId, _) = await api.RegisterAsync("zmieniony@example.com", Token);

        var response = await api.CreateClient().PostAsJsonAsync(Url, new { userId, token = "a" }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<bool> IsConfirmedAsync(string email)
    {
        using var scope = api.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return (await users.FindByEmailAsync(email))!.EmailConfirmed;
    }
}
