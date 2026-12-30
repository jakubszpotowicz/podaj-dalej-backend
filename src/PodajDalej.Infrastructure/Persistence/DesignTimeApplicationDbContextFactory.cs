using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PodajDalej.Infrastructure.Persistence;

/// <summary>
/// Allows `dotnet ef migrations add` to create the DbContext without starting the API.
/// The connection string is only needed when the migration is applied, not scaffolded.
/// </summary>
public sealed class DesignTimeApplicationDbContextFactory
    : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(
            "ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=podajdalej;Username=podajdalej;Password=local-dev-only-change-me";

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new ApplicationDbContext(options);
    }
}
