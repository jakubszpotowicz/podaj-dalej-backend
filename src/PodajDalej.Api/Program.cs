using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PodajDalej.Api.Auth;
using PodajDalej.Api.Photos;
using PodajDalej.Application.Abstractions;
using PodajDalej.Infrastructure;
using PodajDalej.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    // The frontend matches errors to form fields by camelCase names ("email", not "Email").
    if (context.ProblemDetails is HttpValidationProblemDetails validation)
    {
        validation.Errors = validation.Errors.ToDictionary(
            error => JsonNamingPolicy.CamelCase.ConvertName(error.Key),
            error => error.Value);

        if (validation.Status == StatusCodes.Status400BadRequest)
        {
            validation.Title = "Popraw błędy w formularzu.";
        }
    }
});
builder.Services.AddValidation();
builder.Services.AddHealthChecks();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.IsDevelopment());

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication(); // Who is it? Reads the access token.
app.UseAuthorization();  // Are they allowed in? Checks RequireAuthorization().

app.MapAuthEndpoints();
app.MapSessionEndpoints();
app.MapPhotoEndpoints();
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

await app.Services.GetRequiredService<IPhotoStorage>().EnsureReadyAsync();

app.Run();

public partial class Program { }
