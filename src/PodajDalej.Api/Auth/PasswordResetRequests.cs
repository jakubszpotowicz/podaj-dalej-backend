using System.ComponentModel.DataAnnotations;

namespace PodajDalej.Api.Auth;

/// <summary>
/// Data sent by the "forgot password" form.
/// </summary>
public sealed record ForgotPasswordRequest
{
    // The same pattern as in the frontend.
    [Required(ErrorMessage = "Adres e-mail jest wymagany.")]
    [StringLength(254, ErrorMessage = "Adres e-mail jest za długi.")]
    [RegularExpression(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", ErrorMessage = "Podaj poprawny adres e-mail.")]
    public string Email { get; init => field = value?.Trim() ?? ""; } = "";
}

/// <summary>
/// UserId and Token come from the link sent by email.
/// </summary>
public sealed record ResetPasswordRequest
{
    public string? UserId { get; init; }

    public string? Token { get; init; }

    [Required(ErrorMessage = "Hasło jest wymagane.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Hasło musi mieć od 8 do 128 znaków.")]
    public string Password { get; init; } = "";
}
