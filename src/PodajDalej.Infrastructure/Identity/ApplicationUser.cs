using Microsoft.AspNetCore.Identity;

namespace PodajDalej.Infrastructure.Identity;

/// <summary>
/// Application user stored in the standard ASP.NET Core Identity tables.
/// Use Guid keys consistently across Identity and future domain relationships.
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    public string? DisplayName { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
