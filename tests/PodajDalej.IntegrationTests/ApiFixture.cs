using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Xunit;

[assembly: AssemblyFixture(typeof(PodajDalej.IntegrationTests.ApiFixture))]

namespace PodajDalej.IntegrationTests;

/// <summary>
/// Runs the whole API in memory, with a real PostgreSQL and Mailpit in Docker.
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

    public async ValueTask InitializeAsync() =>
        await Task.WhenAll(_postgres.StartAsync(), _mailpit.StartAsync());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Replace addresses from appsettings.json with the test containers.
        builder.UseSetting("ConnectionStrings:DefaultConnection", _postgres.GetConnectionString());
        builder.UseSetting("Email:Host", _mailpit.Hostname);
        builder.UseSetting("Email:Port", _mailpit.GetMappedPublicPort(1025).ToString());
        builder.UseSetting("Frontend:BaseUrl", "http://frontend.test");
    }

    /// <summary>Reads the newest email sent to the given address from Mailpit.</summary>
    public async Task<string> GetEmailHtmlAsync(string recipient, CancellationToken cancellationToken)
    {
        using var mailpit = new HttpClient
        {
            BaseAddress = new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(8025)}")
        };

        var list = await mailpit.GetFromJsonAsync<JsonElement>("/api/v1/messages", cancellationToken);
        var id = list.GetProperty("messages").EnumerateArray()
            .First(message => message.GetProperty("To")[0].GetProperty("Address").GetString() == recipient)
            .GetProperty("ID").GetString();

        var email = await mailpit.GetFromJsonAsync<JsonElement>($"/api/v1/message/{id}", cancellationToken);
        return email.GetProperty("HTML").GetString()!;
    }

    public static Uri FindLink(string html) =>
        new(WebUtility.HtmlDecode(Regex.Match(html, "href=\"([^\"]+)\"").Groups[1].Value));

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _mailpit.DisposeAsync();
    }
}
