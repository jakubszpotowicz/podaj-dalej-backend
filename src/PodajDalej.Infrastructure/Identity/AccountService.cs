using System.Net;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PodajDalej.Application.Abstractions;
using PodajDalej.Application.Accounts;
using PodajDalej.Infrastructure.Persistence;

namespace PodajDalej.Infrastructure.Identity;

public sealed class AccountService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    IEmailSender emailSender,
    IOptions<FrontendOptions> frontendOptions,
    ILogger<AccountService> logger) : IAccountService
{
    public async Task<RegisterResult> RegisterAsync(
        string email,
        string displayName,
        string password,
        CancellationToken cancellationToken = default)
    {
        // 1. Save the account. Identity hashes the password and leaves EmailConfirmed = false.
        // Users log in with their email, so it is also the Identity user name.
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = displayName
        };

        var result = await userManager.CreateAsync(user, password);

        if (result.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
        {
            return RegisterResult.EmailTaken;
        }

        if (!result.Succeeded)
        {
            var codes = string.Join(", ", result.Errors.Select(error => error.Code));
            throw new InvalidOperationException($"Identity rejected the new account: {codes}");
        }

        // 2. Send the activation link. Without it the account is useless and the email
        // address stays taken, so remove the account when sending fails.
        try
        {
            await SendActivationEmailAsync(user, email, displayName, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Activation email could not be sent. Removing the new account.");
            await userManager.DeleteAsync(user);
            return RegisterResult.EmailNotSent;
        }

        return RegisterResult.Success;
    }

    public async Task<bool> ConfirmEmailAsync(string? userId, string? token)
    {
        var (user, decodedToken) = await ReadLinkAsync(userId, token);
        if (user is null)
        {
            return false;
        }

        // Identity checks the token and sets EmailConfirmed = true.
        var result = await userManager.ConfirmEmailAsync(user, decodedToken);
        return result.Succeeded;
    }

    public async Task SendPasswordResetAsync(string email, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return;
        }

        try
        {
            await SendPasswordResetEmailAsync(user, email, cancellationToken);
        }
        catch (Exception exception)
        {
            // Only log it. An error in the response would reveal that the account exists.
            logger.LogError(exception, "Password reset email could not be sent.");
        }
    }

    public async Task<bool> ResetPasswordAsync(
        string? userId,
        string? token,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        // 1. Identity checks the token and saves the new password. Every password change makes
        // older tokens invalid, so the link works only once.
        var (user, decodedToken) = await ReadLinkAsync(userId, token);
        if (user is null || !(await userManager.ResetPasswordAsync(user, decodedToken, newPassword)).Succeeded)
        {
            return false;
        }

        // 2. Log out everywhere, because someone else may have known the old password.
        await dbContext.RefreshTokens
            .Where(refreshToken => refreshToken.UserId == user.Id)
            .ExecuteDeleteAsync(cancellationToken);

        // 3. The link came by email, so the address is confirmed and the lock after wrong
        // passwords is no longer needed.
        user.EmailConfirmed = true;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        await userManager.UpdateAsync(user);

        return true;
    }

    private async Task SendActivationEmailAsync(
        ApplicationUser user,
        string email,
        string displayName,
        CancellationToken cancellationToken)
    {
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var link = CreateLink("confirm-email", user, token);

        // HtmlEncode: the display name comes from the user and must not inject HTML.
        var body = $"""
            <p>Cześć {WebUtility.HtmlEncode(displayName)}!</p>
            <p>Kliknij link, aby potwierdzić adres e-mail i aktywować konto w Podaj Dalej:</p>
            <p><a href="{WebUtility.HtmlEncode(link)}">Potwierdź adres e-mail</a></p>
            <p>Link jest ważny 24 godziny.</p>
            <p>Jeśli to nie Ty zakładasz konto, zignoruj tę wiadomość.</p>
            """;

        await emailSender.SendAsync(email, "Potwierdź adres e-mail", body, cancellationToken);
    }

    private async Task SendPasswordResetEmailAsync(
        ApplicationUser user,
        string email,
        CancellationToken cancellationToken)
    {
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var link = CreateLink("reset-password", user, token);

        var body = $"""
            <p>Cześć {WebUtility.HtmlEncode(user.DisplayName)}!</p>
            <p>Kliknij link, aby ustawić nowe hasło w Podaj Dalej:</p>
            <p><a href="{WebUtility.HtmlEncode(link)}">Ustaw nowe hasło</a></p>
            <p>Link jest ważny 24 godziny i działa tylko raz.</p>
            <p>Jeśli to nie Ty prosisz o zmianę hasła, zignoruj tę wiadomość.</p>
            """;

        await emailSender.SendAsync(email, "Ustaw nowe hasło", body, cancellationToken);
    }

    // The token contains characters like "+" and "/", which would break the link.
    private string CreateLink(string page, ApplicationUser user, string token)
    {
        var urlToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        return $"{frontendOptions.Value.BaseUrl}/{page}?userId={user.Id}&token={urlToken}";
    }

    /// <summary>Reverses CreateLink. User is null when the link is damaged.</summary>
    private async Task<(ApplicationUser? User, string Token)> ReadLinkAsync(string? userId, string? token)
    {
        if (!Guid.TryParse(userId, out var id) || string.IsNullOrEmpty(token))
        {
            return (null, "");
        }

        try
        {
            var decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
            return (await userManager.FindByIdAsync(id.ToString()), decodedToken);
        }
        catch (FormatException)
        {
            return (null, ""); // The link was cut or changed.
        }
    }
}
