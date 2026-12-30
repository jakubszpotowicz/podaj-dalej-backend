using System.ComponentModel.DataAnnotations;

namespace PodajDalej.Api.Auth;

/// <summary>
/// Data sent by the registration form. Attributes are checked before the endpoint runs.
/// </summary>
public sealed record RegisterRequest
{
    // Trim first, so that spaces do not count towards the length.
    [Required(ErrorMessage = "Nazwa użytkownika jest wymagana.")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "Nazwa użytkownika musi mieć od 3 do 80 znaków.")]
    public string Username { get; init => field = value?.Trim() ?? ""; } = "";

    // The same pattern as in the frontend.
    [Required(ErrorMessage = "Adres e-mail jest wymagany.")]
    [StringLength(254, ErrorMessage = "Adres e-mail jest za długi.")]
    [RegularExpression(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", ErrorMessage = "Podaj poprawny adres e-mail.")]
    public string Email { get; init => field = value?.Trim() ?? ""; } = "";

    [Required(ErrorMessage = "Hasło jest wymagane.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Hasło musi mieć od 8 do 128 znaków.")]
    public string Password { get; init; } = "";
}
