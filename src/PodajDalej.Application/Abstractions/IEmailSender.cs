namespace PodajDalej.Application.Abstractions;

/// <summary>
/// Application-level email boundary. Infrastructure will provide the SMTP implementation
/// (Mailpit locally; a provider such as Resend can be added later).
/// </summary>
public interface IEmailSender
{
    Task SendAsync(
        string recipient,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default);
}
