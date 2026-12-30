using Microsoft.EntityFrameworkCore;
using PodajDalej.Infrastructure;
using PodajDalej.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Ok(new
{
    application = "Podaj Dalej API",
    status = "running",
    environment = app.Environment.EnvironmentName
}));

// Apply committed EF migrations on startup. Add the initial migration using the
// command in README before relying on the Identity tables in a fresh database.
await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await dbContext.Database.MigrateAsync();
}

app.Run();

public partial class Program { }
