namespace PodajDalej.Infrastructure.Identity;

/// <summary>
/// One row is one logged-in browser. Only the hash is stored, so a stolen database
/// does not let anyone log in.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public ApplicationUser User { get; set; } = null!;

    public required string TokenHash { get; set; }

    public DateTimeOffset ExpiresAtUtc { get; set; }
}
