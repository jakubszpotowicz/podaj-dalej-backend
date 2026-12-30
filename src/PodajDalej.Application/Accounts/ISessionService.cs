namespace PodajDalej.Application.Accounts;

/// <summary>
/// Logging in, refreshing the session and logging out.
/// </summary>
public interface ISessionService
{
    Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default);

    /// <summary>Exchanges a refresh token for new tokens. Returns null when it is invalid or expired.</summary>
    Task<Session?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default);
}

public enum LoginStatus
{
    Success,
    InvalidCredentials,
    EmailNotConfirmed,
    LockedOut
}

/// <summary>Session is set only when Status is Success.</summary>
public sealed record LoginResult(LoginStatus Status, Session? Session = null);

public sealed record Session(
    Guid UserId,
    string Email,
    string Username,
    string AccessToken,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAtUtc);
