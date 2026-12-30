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
}

public enum RegisterResult
{
    Success,
    EmailTaken,
    EmailNotSent
}
