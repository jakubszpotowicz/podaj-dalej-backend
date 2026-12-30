using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PodajDalej.Infrastructure.Identity;

namespace PodajDalej.Infrastructure.Persistence;

/// <summary>
/// EF Core context. Inherits from IdentityDbContext so EF maps users, roles,
/// claims, logins, user-role relationships and tokens to the standard AspNet* tables.
/// </summary>
public sealed class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity's base mappings must be applied before application-specific changes.
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(user => user.DisplayName).HasMaxLength(80);
            entity.Property(user => user.CreatedAtUtc).IsRequired();
        });
    }
}
