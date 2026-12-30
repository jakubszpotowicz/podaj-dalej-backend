namespace PodajDalej.Application.Accounts;

/// <summary>
/// Operations on user accounts. The implementation uses ASP.NET Core Identity.
/// </summary>
public interface IAccountService
{
    Task<RegisterResult> RegisterAsync(
        string email,
        string displayName,
        string password,
        CancellationToken cancellationToken = default);

    /// <summary>Returns false when the link is invalid or expired.</summary>
    Task<bool> ConfirmEmailAsync(string? userId, string? token);

    /// <summary>Sends a link for setting a new password. Does nothing when the account does not exist.</summary>
    Task SendPasswordResetAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Returns false when the link is invalid, expired or already used.</summary>
    Task<bool> ResetPasswordAsync(
        string? userId, string? token, string newPassword, CancellationToken cancellationToken = default);
}

public enum RegisterResult
{
    Success,
    EmailTaken,
    EmailNotSent
}
