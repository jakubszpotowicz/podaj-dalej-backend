using System.Net.Http.Json;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.Options;
using PodajDalej.Infrastructure.Email;
using Xunit;

namespace PodajDalej.IntegrationTests.Email;

/// <summary>
/// Starts a real Mailpit in Docker, sends an email and reads it back through the Mailpit API.
/// </summary>
public sealed class SmtpEmailSenderTests : IAsyncLifetime
{
    private const int SmtpPort = 1025;
    private const int HttpPort = 8025;

    // Docker picks free ports on the host, so the test does not clash with docker compose.
    private readonly IContainer _mailpit = new ContainerBuilder("axllent/mailpit:v1.27.4")
        .WithPortBinding(SmtpPort, assignRandomHostPort: true)
        .WithPortBinding(HttpPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
            request => request.ForPort(HttpPort).ForPath("/readyz")))
        .Build();

    public async ValueTask InitializeAsync() => await _mailpit.StartAsync();

    public async ValueTask DisposeAsync() => await _mailpit.DisposeAsync();

    [Fact]
    public async Task SendAsync_DeliversMessageToMailpit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var sender = new SmtpEmailSender(Options.Create(new EmailOptions
        {
            Host = _mailpit.Hostname,
            Port = _mailpit.GetMappedPublicPort(SmtpPort),
            From = "no-reply@podaj-dalej.local",
            UseSsl = false
        }));

        await sender.SendAsync(
            "jan@example.com",
            "Potwierdź adres e-mail",
            "<p>Zażółć gęślą jaźń</p>",
            cancellationToken);

        using var http = new HttpClient();
        var url = $"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(HttpPort)}/api/v1/message/latest";
        var message = await http.GetFromJsonAsync<JsonElement>(url, cancellationToken);

        Assert.Equal("no-reply@podaj-dalej.local", message.GetProperty("From").GetProperty("Address").GetString());
        Assert.Equal("jan@example.com", message.GetProperty("To")[0].GetProperty("Address").GetString());
        Assert.Equal("Potwierdź adres e-mail", message.GetProperty("Subject").GetString());
        Assert.Contains("Zażółć gęślą jaźń", message.GetProperty("HTML").GetString());
    }
}
