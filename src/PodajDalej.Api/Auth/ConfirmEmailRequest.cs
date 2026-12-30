namespace PodajDalej.Api.Auth;

/// <summary>
/// Values taken by the frontend from the activation link.
/// </summary>
public sealed record ConfirmEmailRequest(string? UserId, string? Token);
