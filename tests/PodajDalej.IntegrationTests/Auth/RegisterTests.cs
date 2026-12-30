using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using PodajDalej.Application.Abstractions;
using PodajDalej.Infrastructure.Identity;
using Xunit;

namespace PodajDalej.IntegrationTests.Auth;

public sealed class RegisterTests(ApiFixture api)
{
    private const string Url = "/api/v1/auth/register";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Register_CreatesUnconfirmedAccountAndSendsLink()
    {
        // The apostrophe is valid in an email, but not in default Identity user names.
        const string email = "jan.o'nowak@example.com";

        var response = await api.CreateClient().PostAsJsonAsync(
            Url, new { username = "  Jan <b>Żak</b>  ", email, password = "haslo123" }, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var scope = api.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email);
        Assert.NotNull(user);
        Assert.False(user.EmailConfirmed);
        Assert.Equal("Jan <b>Żak</b>", user.DisplayName);
        Assert.DoesNotContain("haslo123", user.PasswordHash);

        var html = await api.GetEmailHtmlAsync(email, Token);
        Assert.DoesNotContain("<b>", html);

        var link = ApiFixture.FindLink(html);
        var query = QueryHelpers.ParseQuery(link.Query);
        Assert.Equal("http://frontend.test/confirm-email", link.GetLeftPart(UriPartial.Path));
        Assert.Equal(user.Id.ToString(), query["userId"].ToString());
        Assert.NotEmpty(query["token"].ToString());
    }

    [Theory]
    [InlineData("Jan", "a@example.com", "1234567", "password")]
    [InlineData("Jan", "to-nie-email", "haslo123", "email")]
    [InlineData(" a ", "a@example.com", "haslo123", "username")]
    [InlineData(null, "a@example.com", "haslo123", "username")]
    public async Task Register_RejectsInvalidData(
        string? username, string email, string password, string invalidField)
    {
        var response = await api.CreateClient().PostAsJsonAsync(Url, new { username, email, password }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        var error = Assert.Single(problem.GetProperty("errors").EnumerateObject());
        Assert.Equal(invalidField, error.Name);
    }

    [Fact]
    public async Task Register_RejectsTakenEmail_IgnoringLetterCase()
    {
        var client = api.CreateClient();
        await client.PostAsJsonAsync(
            Url, new { username = "Ola", email = "ola@example.com", password = "haslo123" }, Token);

        var response = await client.PostAsJsonAsync(
            Url, new { username = "Inna", email = "OLA@example.com", password = "haslo123" }, Token);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.True(problem.GetProperty("errors").TryGetProperty("email", out _));
    }

    [Fact]
    public async Task Register_RemovesAccount_WhenEmailCannotBeSent()
    {
        const string email = "pech@example.com";
        await using var brokenApi = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddTransient<IEmailSender, BrokenEmailSender>()));

        var response = await brokenApi.CreateClient().PostAsJsonAsync(
            Url, new { username = "Pech", email, password = "haslo123" }, Token);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var scope = api.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Null(await users.FindByEmailAsync(email));
    }

    private sealed class BrokenEmailSender : IEmailSender
    {
        public Task SendAsync(string recipient, string subject, string htmlBody, CancellationToken cancellationToken) =>
            throw new IOException("Mail server is down.");
    }
}
