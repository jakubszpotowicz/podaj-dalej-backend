using System.ComponentModel.DataAnnotations;

namespace PodajDalej.Api.Auth;

/// <summary>
/// Data sent by the login form.
/// </summary>
public sealed record LoginRequest
{
    [Required(ErrorMessage = "Adres e-mail jest wymagany.")]
    [StringLength(254, ErrorMessage = "Adres e-mail jest za długi.")]
    public string Email { get; init => field = value?.Trim() ?? ""; } = "";

    [Required(ErrorMessage = "Hasło jest wymagane.")]
    [StringLength(128, ErrorMessage = "Hasło jest za długie.")]
    public string Password { get; init; } = "";
}
