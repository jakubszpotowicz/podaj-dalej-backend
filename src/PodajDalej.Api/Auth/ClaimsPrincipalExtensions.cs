using System.Security.Claims;

namespace PodajDalej.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>ID of the logged-in user. Use only in endpoints with RequireAuthorization().</summary>
    public static Guid GetUserId(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue("sub")!);
}
