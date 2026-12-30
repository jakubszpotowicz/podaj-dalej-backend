using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using PodajDalej.Application.Accounts;
using PodajDalej.Infrastructure.Persistence;

namespace PodajDalej.Infrastructure.Identity;

public sealed class SessionService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    AccessTokenGenerator accessTokens) : ISessionService
{
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(14);

    public async Task<LoginResult> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        // 1. Find the account. A wrong email and a wrong password give the same answer.
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return new LoginResult(LoginStatus.InvalidCredentials);
        }

        // 2. Stop when the account is locked, even if the password is correct.
        if (await userManager.IsLockedOutAsync(user))
        {
            return new LoginResult(LoginStatus.LockedOut);
        }

        // 3. Check the password. Identity counts failures and locks the account after the fifth one.
        if (!await userManager.CheckPasswordAsync(user, password))
        {
            await userManager.AccessFailedAsync(user);
            return new LoginResult(await userManager.IsLockedOutAsync(user)
                ? LoginStatus.LockedOut
                : LoginStatus.InvalidCredentials);
        }

        await userManager.ResetAccessFailedCountAsync(user);

        // 4. Only the owner of the password learns that the email is not confirmed.
        if (!user.EmailConfirmed)
        {
            return new LoginResult(LoginStatus.EmailNotConfirmed);
        }

        // 5. Save the new session and remove the expired ones of this user.
        var now = DateTimeOffset.UtcNow;
        await dbContext.RefreshTokens
            .Where(token => token.UserId == user.Id && token.ExpiresAtUtc <= now)
            .ExecuteDeleteAsync(cancellationToken);

        var refreshToken = GenerateRefreshToken();
        var expiresAt = now.Add(RefreshTokenLifetime);
        dbContext.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = Hash(refreshToken),
            ExpiresAtUtc = expiresAt
        });
        await dbContext.SaveChangesAsync(cancellationToken);

        return new LoginResult(LoginStatus.Success, CreateSession(user, refreshToken, expiresAt));
    }

    public async Task<Session?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var oldHash = Hash(refreshToken);
        var newToken = GenerateRefreshToken();
        var newHash = Hash(newToken);
        var expiresAt = now.Add(RefreshTokenLifetime);

        // Replace the old hash with the new one in a single SQL command.
        // Two requests with the same token cannot both succeed.
        var updated = await dbContext.RefreshTokens
            .Where(token => token.TokenHash == oldHash && token.ExpiresAtUtc > now)
            .ExecuteUpdateAsync(
                row => row
                    .SetProperty(token => token.TokenHash, newHash)
                    .SetProperty(token => token.ExpiresAtUtc, expiresAt),
                cancellationToken);

        if (updated == 0)
        {
            return null;
        }

        var user = await dbContext.RefreshTokens
            .Where(token => token.TokenHash == newHash)
            .Select(token => token.User)
            .SingleAsync(cancellationToken);

        return CreateSession(user, newToken, expiresAt);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var hash = Hash(refreshToken);
        await dbContext.RefreshTokens
            .Where(token => token.TokenHash == hash)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private Session CreateSession(ApplicationUser user, string refreshToken, DateTimeOffset expiresAt) =>
        new(user.Id, user.Email!, user.DisplayName ?? "", accessTokens.Create(user), refreshToken, expiresAt);

    private static string GenerateRefreshToken() =>
        WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    // A fast hash is enough here: unlike a password, a random token cannot be guessed.
    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
