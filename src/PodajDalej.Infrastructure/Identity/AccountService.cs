using System.Net;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PodajDalej.Application.Abstractions;
using PodajDalej.Application.Accounts;

namespace PodajDalej.Infrastructure.Identity;

public sealed class AccountService(
    UserManager<ApplicationUser> userManager,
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
        if (!Guid.TryParse(userId, out var id) || string.IsNullOrEmpty(token))
        {
            return false;
        }

        var user = await userManager.FindByIdAsync(id.ToString());
        if (user is null)
        {
            return false;
        }

        string decodedToken;
        try
        {
            decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        }
        catch (FormatException)
        {
            return false; // The link was cut or changed.
        }

        // Identity checks the token and sets EmailConfirmed = true.
        var result = await userManager.ConfirmEmailAsync(user, decodedToken);
        return result.Succeeded;
    }

    private async Task SendActivationEmailAsync(
        ApplicationUser user,
        string email,
        string displayName,
        CancellationToken cancellationToken)
    {
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);

        // The token contains characters like "+" and "/", which would break the link.
        var urlToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var link = $"{frontendOptions.Value.BaseUrl}/confirm-email?userId={user.Id}&token={urlToken}";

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
}
