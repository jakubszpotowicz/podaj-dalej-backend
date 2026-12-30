using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Testcontainers.PostgreSql;
using Xunit;

[assembly: AssemblyFixture(typeof(PodajDalej.IntegrationTests.ApiFixture))]

namespace PodajDalej.IntegrationTests;

/// <summary>
/// Runs the whole API in memory, with a real PostgreSQL, Mailpit and RustFS in Docker.
/// Shared by all tests, so the containers start only once.
/// </summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres =
        new PostgreSqlBuilder("postgis/postgis:18-3.6-alpine").Build();

    private readonly IContainer _mailpit = new ContainerBuilder("axllent/mailpit:v1.27.4")
        .WithPortBinding(1025, assignRandomHostPort: true)
        .WithPortBinding(8025, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
            request => request.ForPort(8025).ForPath("/readyz")))
        .Build();

    private readonly IContainer _rustfs = RustFsContainer.Create();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _mailpit.StartAsync(), _rustfs.StartAsync());

        // Start the API now, so that migrations finish before the tests run in parallel.
        StartServer();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Replace addresses from appsettings.json with the test containers.
        builder.UseSetting("ConnectionStrings:DefaultConnection", _postgres.GetConnectionString());
        builder.UseSetting("Email:Host", _mailpit.Hostname);
        builder.UseSetting("Email:Port", _mailpit.GetMappedPublicPort(1025).ToString());
        builder.UseSetting("PhotoStorage:Endpoint", RustFsContainer.GetAddress(_rustfs));
        builder.UseSetting("PhotoStorage:PublicEndpoint", RustFsContainer.GetAddress(_rustfs));
        builder.UseSetting("Frontend:BaseUrl", "http://frontend.test");
    }

    /// <summary>Reads the newest email sent to the given address from Mailpit.</summary>
    public async Task<string> GetEmailHtmlAsync(string recipient, CancellationToken cancellationToken)
    {
        using var mailpit = new HttpClient
        {
            BaseAddress = new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(8025)}")
        };

        var list = await mailpit.GetFromJsonAsync<JsonElement>("/api/v1/messages?limit=500", cancellationToken);
        var id = list.GetProperty("messages").EnumerateArray()
            .First(message => message.GetProperty("To")[0].GetProperty("Address").GetString() == recipient)
            .GetProperty("ID").GetString();

        var email = await mailpit.GetFromJsonAsync<JsonElement>($"/api/v1/message/{id}", cancellationToken);
        return email.GetProperty("HTML").GetString()!;
    }

    public static Uri FindLink(string html) =>
        new(WebUtility.HtmlDecode(Regex.Match(html, "href=\"([^\"]+)\"").Groups[1].Value));

    /// <summary>Creates an account (password "haslo123") and returns the data from the activation link.</summary>
    public async Task<(string UserId, string Token)> RegisterAsync(string email, CancellationToken cancellationToken)
    {
        var response = await CreateClient().PostAsJsonAsync(
            "/api/v1/auth/register", new { username = "Test", email, password = "haslo123" }, cancellationToken);
        response.EnsureSuccessStatusCode();

        var query = QueryHelpers.ParseQuery(FindLink(await GetEmailHtmlAsync(email, cancellationToken)).Query);
        return (query["userId"].ToString(), query["token"].ToString());
    }

    /// <summary>Creates an account that can log in.</summary>
    public async Task<string> CreateActiveUserAsync(string email, CancellationToken cancellationToken)
    {
        var (userId, token) = await RegisterAsync(email, cancellationToken);
        var response = await CreateClient().PostAsJsonAsync(
            "/api/v1/auth/confirm-email", new { userId, token }, cancellationToken);
        response.EnsureSuccessStatusCode();
        return userId;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _mailpit.DisposeAsync();
        await _rustfs.DisposeAsync();
    }
}
