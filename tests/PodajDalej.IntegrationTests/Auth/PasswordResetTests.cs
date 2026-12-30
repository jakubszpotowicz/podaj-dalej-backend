using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using PodajDalej.Application.Abstractions;
using Xunit;

namespace PodajDalej.IntegrationTests.Auth;

public sealed class PasswordResetTests(ApiFixture api)
{
    private const string BaseUrl = "/api/v1/auth";
    private const string OldPassword = "haslo123";
    private const string NewPassword = "nowe-haslo";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly HttpClient _client = api.CreateClient(
        new WebApplicationFactoryClientOptions { HandleCookies = false });

    [Fact]
    public async Task Reset_ChangesPasswordAndLinkWorksOnlyOnce()
    {
        const string email = "reset@example.com";
        await api.CreateActiveUserAsync(email, Token);
        var (userId, token) = await RequestLinkAsync(_client, email);

        Assert.Equal(HttpStatusCode.NoContent, await ResetAsync(_client, userId, token, NewPassword));

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(email, OldPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, NewPassword)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, await ResetAsync(_client, userId, token, "jeszcze-inne"));
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_GivesSameAnswerWhenAccountDoesNotExist()
    {
        const string email = "nie-istnieje@example.com";

        var response = await _client.PostAsJsonAsync($"{BaseUrl}/forgot-password", new { email }, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await Assert.ThrowsAsync<InvalidOperationException>(() => api.GetEmailHtmlAsync(email, Token));
    }

    [Fact]
    public async Task ForgotPassword_GivesSameAnswerWhenEmailCannotBeSent()
    {
        const string email = "awaria@example.com";
        await api.CreateActiveUserAsync(email, Token);
        await using var brokenApi = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddTransient<IEmailSender, BrokenEmailSender>()));

        var response = await brokenApi.CreateClient().PostAsJsonAsync(
            $"{BaseUrl}/forgot-password", new { email }, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Reset_LogsOutEverywhere()
    {
        const string email = "reset-sesje@example.com";
        await api.CreateActiveUserAsync(email, Token);
        var login = await LoginAsync(email, OldPassword);
        var cookie = login.Headers.GetValues("Set-Cookie").Single().Split(';')[0];

        var (userId, token) = await RequestLinkAsync(_client, email);
        await ResetAsync(_client, userId, token, NewPassword);

        var refresh = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/refresh");
        refresh.Headers.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(refresh, Token)).StatusCode);
    }

    [Fact]
    public async Task Reset_UnlocksAccount()
    {
        const string email = "reset-blokada@example.com";
        await api.CreateActiveUserAsync(email, Token);
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            await LoginAsync(email, "zle");
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await LoginAsync(email, OldPassword)).StatusCode);

        var (userId, token) = await RequestLinkAsync(_client, email);
        await ResetAsync(_client, userId, token, NewPassword);

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task Reset_ConfirmsEmailWhenActivationLinkWasLost()
    {
        const string email = "reset-aktywacja@example.com";
        await api.RegisterAsync(email, Token);

        var (userId, token) = await RequestLinkAsync(_client, email);
        await ResetAsync(_client, userId, token, NewPassword);

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task Reset_RejectsWrongDataAndLeavesLinkUsable()
    {
        const string email = "reset-bledy@example.com";
        var (_, activationToken) = await api.RegisterAsync(email, Token);
        var (userId, token) = await RequestLinkAsync(_client, email);
        var otherUserId = await api.CreateActiveUserAsync("reset-inny@example.com", Token);

        Assert.Equal(HttpStatusCode.BadRequest, await ResetAsync(_client, null, null, NewPassword));
        Assert.Equal(HttpStatusCode.BadRequest, await ResetAsync(_client, otherUserId, token, NewPassword));
        // An activation link must not work as a password link.
        Assert.Equal(HttpStatusCode.BadRequest, await ResetAsync(_client, userId, activationToken, NewPassword));

        var shortPassword = await _client.PostAsJsonAsync(
            $"{BaseUrl}/reset-password", new { userId, token, password = "krotkie" }, Token);
        var problem = await shortPassword.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal("Hasło musi mieć od 8 do 128 znaków.",
            problem.GetProperty("errors").GetProperty("password")[0].GetString());

        Assert.Equal(HttpStatusCode.NoContent, await ResetAsync(_client, userId, token, NewPassword));
    }

    [Fact]
    public async Task LinksFromEmails_StopWorkingAfterTheirLifetime()
    {
        const string email = "reset-termin@example.com";
        var (activationUserId, activationToken) = await api.RegisterAsync(email, Token);
        var (userId, token) = await RequestLinkAsync(_client, email);

        // The same API, but links live for 1 millisecond instead of 24 hours.
        await using var laterApi = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.Configure<DataProtectionTokenProviderOptions>(
                options => options.TokenLifespan = TimeSpan.FromMilliseconds(1))));
        var later = laterApi.CreateClient();

        Assert.Equal(HttpStatusCode.BadRequest, await ResetAsync(later, userId, token, NewPassword));
        var confirm = await later.PostAsJsonAsync(
            $"{BaseUrl}/confirm-email", new { userId = activationUserId, token = activationToken }, Token);
        Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode);

        // Both links are correct, only too old for the other API.
        Assert.Equal(HttpStatusCode.NoContent, await ResetAsync(_client, userId, token, NewPassword));
    }

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _client.PostAsJsonAsync($"{BaseUrl}/login", new { email, password }, Token);

    private async Task<(string UserId, string Token)> RequestLinkAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync($"{BaseUrl}/forgot-password", new { email }, Token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var link = ApiFixture.FindLink(await api.GetEmailHtmlAsync(email, Token));
        Assert.Equal("/reset-password", link.AbsolutePath);
        var query = QueryHelpers.ParseQuery(link.Query);
        return (query["userId"].ToString(), query["token"].ToString());
    }

    private static async Task<HttpStatusCode> ResetAsync(HttpClient client, string? userId, string? token, string password) =>
        (await client.PostAsJsonAsync($"{BaseUrl}/reset-password", new { userId, token, password }, Token)).StatusCode;

    private sealed class BrokenEmailSender : IEmailSender
    {
        public Task SendAsync(string recipient, string subject, string htmlBody, CancellationToken cancellationToken) =>
            throw new IOException("Mail server is down.");
    }
}
