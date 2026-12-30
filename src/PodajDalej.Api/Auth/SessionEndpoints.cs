using System.Security.Claims;
using PodajDalej.Application.Accounts;

namespace PodajDalej.Api.Auth;

public static class SessionEndpoints
{
    private const string BasePath = "/api/v1/auth";
    private const string CookieName = "refreshToken";

    public static void MapSessionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(BasePath).WithTags("Auth");

        group.MapPost("/login", LoginAsync)
            .WithName("Login")
            .WithSummary("Loguje użytkownika i ustawia ciasteczko z tokenem odświeżania.")
            .WithDescription("Token dostępu jest ważny 15 minut. Po 5 błędnych próbach konto blokuje się na 15 minut. "
                + "403 oznacza blokadę albo niepotwierdzony adres e-mail.")
            .Produces<LoginResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .WithExample(new { email = "gracz@example.com", password = "przykladowe-haslo" })
            .WithExample(new
            {
                user = new { id = "3f2b1c9e-5d4a-4c1b-9a57-0c1d2e3f4a5b", email = "gracz@example.com", username = "Gracz" },
                accessToken = "naglowek.dane.podpis"
            }, StatusCodes.Status200OK)
            .WithExample(new
            {
                title = "Popraw błędy w formularzu.",
                status = 400,
                errors = new { email = new[] { "Adres e-mail jest wymagany." } }
            }, StatusCodes.Status400BadRequest)
            .WithExample(new { title = "Nieprawidłowy adres e-mail lub hasło.", status = 401 }, StatusCodes.Status401Unauthorized)
            .WithExample(new { title = "Konto jest zablokowane na 15 minut po zbyt wielu błędnych próbach.", status = 403 }, StatusCodes.Status403Forbidden);

        group.MapPost("/refresh", RefreshAsync)
            .WithName("Refresh")
            .WithSummary("Wydaje nowy token dostępu i wymienia token odświeżania.")
            .WithDescription("Token odświeżania jest w ciasteczku HttpOnly. Po użyciu poprzedni przestaje działać.")
            .Produces<RefreshResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .WithExample(new { accessToken = "naglowek.dane.podpis" }, StatusCodes.Status200OK)
            .WithExample(new { title = "Sesja wygasła. Zaloguj się ponownie.", status = 401 }, StatusCodes.Status401Unauthorized);

        group.MapPost("/logout", LogoutAsync)
            .WithName("Logout")
            .WithSummary("Unieważnia token odświeżania i usuwa ciasteczko.")
            .WithDescription("Kończy sesję tylko w tej przeglądarce. Działa także wtedy, gdy sesja już wygasła.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapGet("/me", GetCurrentUser)
            .RequireAuthorization()
            .WithName("GetCurrentUser")
            .WithSummary("Zwraca zalogowanego użytkownika, np. po odświeżeniu strony.")
            .WithDescription("Wymaga nagłówka Authorization: Bearer z tokenem dostępu.")
            .Produces<UserResponse>()
            .Produces(StatusCodes.Status401Unauthorized)
            .WithExample(new { id = "3f2b1c9e-5d4a-4c1b-9a57-0c1d2e3f4a5b", email = "gracz@example.com", username = "Gracz" }, StatusCodes.Status200OK);
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        ISessionService sessionService,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var result = await sessionService.LoginAsync(request.Email, request.Password, cancellationToken);

        switch (result.Status)
        {
            case LoginStatus.Success:
                var session = result.Session!;
                SetRefreshCookie(httpContext, session);
                return Results.Ok(new LoginResponse(
                    new UserResponse(session.UserId.ToString(), session.Email, session.Username),
                    session.AccessToken));

            case LoginStatus.InvalidCredentials:
                return Results.Problem(
                    title: "Nieprawidłowy adres e-mail lub hasło.",
                    statusCode: StatusCodes.Status401Unauthorized);

            case LoginStatus.EmailNotConfirmed:
                return Results.Problem(
                    title: "Najpierw potwierdź adres e-mail. Link jest w wiadomości, którą wysłaliśmy.",
                    statusCode: StatusCodes.Status403Forbidden);

            case LoginStatus.LockedOut:
                return Results.Problem(
                    title: "Konto jest zablokowane na 15 minut po zbyt wielu błędnych próbach.",
                    statusCode: StatusCodes.Status403Forbidden);

            default:
                throw new InvalidOperationException($"Unknown result: {result.Status}");
        }
    }

    private static async Task<IResult> RefreshAsync(
        ISessionService sessionService,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var refreshToken = httpContext.Request.Cookies[CookieName];
        var session = string.IsNullOrEmpty(refreshToken)
            ? null
            : await sessionService.RefreshAsync(refreshToken, cancellationToken);

        if (session is null)
        {
            // Leave the cookie alone: another tab may have just replaced it with a valid one.
            return Results.Problem(
                title: "Sesja wygasła. Zaloguj się ponownie.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        SetRefreshCookie(httpContext, session);
        return Results.Ok(new RefreshResponse(session.AccessToken));
    }

    private static async Task<IResult> LogoutAsync(
        ISessionService sessionService,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var refreshToken = httpContext.Request.Cookies[CookieName];
        if (!string.IsNullOrEmpty(refreshToken))
        {
            await sessionService.LogoutAsync(refreshToken, cancellationToken);
        }

        httpContext.Response.Cookies.Delete(CookieName, CreateCookieOptions());
        return Results.NoContent();
    }

    // The data comes from the access token, so the database is not needed.
    private static IResult GetCurrentUser(ClaimsPrincipal user) =>
        Results.Ok(new UserResponse(
            user.FindFirstValue("sub")!,
            user.FindFirstValue("email")!,
            user.FindFirstValue("name")!));

    private static void SetRefreshCookie(HttpContext httpContext, Session session)
    {
        var options = CreateCookieOptions();
        options.Expires = session.RefreshTokenExpiresAtUtc;
        httpContext.Response.Cookies.Append(CookieName, session.RefreshToken, options);
    }

    private static CookieOptions CreateCookieOptions() => new()
    {
        HttpOnly = true,                  // JavaScript cannot read it.
        Secure = true,                    // Sent only over HTTPS (browsers also allow localhost).
        SameSite = SameSiteMode.Strict,   // Not sent when another website makes the request.
        Path = BasePath                   // Sent only to the auth endpoints.
    };
}
