using PodajDalej.Application.Accounts;

namespace PodajDalej.Api.Auth;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Auth");

        group.MapPost("/register", RegisterAsync)
            .WithName("Register")
            .WithSummary("Zakłada konto i wysyła e-mail z linkiem aktywacyjnym.")
            .WithDescription("Konto jest niepotwierdzone, dlatego odpowiedź nie zawiera tokenu dostępu.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesValidationProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        group.MapPost("/confirm-email", ConfirmEmailAsync)
            .WithName("ConfirmEmail")
            .WithSummary("Aktywuje konto na podstawie danych z linku aktywacyjnego.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest);
    }

    private static async Task<IResult> ConfirmEmailAsync(
        ConfirmEmailRequest request,
        IAccountService accountService)
    {
        var confirmed = await accountService.ConfirmEmailAsync(request.UserId, request.Token);

        return confirmed
            ? Results.NoContent()
            : Results.Problem(
                title: "Link aktywacyjny jest nieprawidłowy lub wygasł.",
                statusCode: StatusCodes.Status400BadRequest);
    }

    private static async Task<IResult> RegisterAsync(
        RegisterRequest request,
        IAccountService accountService,
        CancellationToken cancellationToken)
    {
        var result = await accountService.RegisterAsync(
            request.Email, request.Username, request.Password, cancellationToken);

        return result switch
        {
            RegisterResult.Success => Results.NoContent(),
            RegisterResult.EmailTaken => Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["email"] = ["Konto z tym adresem e-mail już istnieje."]
                },
                title: "Konto z tym adresem e-mail już istnieje.",
                statusCode: StatusCodes.Status409Conflict),
            RegisterResult.EmailNotSent => Results.Problem(
                title: "Nie udało się wysłać wiadomości aktywacyjnej. Spróbuj ponownie później.",
                statusCode: StatusCodes.Status503ServiceUnavailable),
            _ => throw new InvalidOperationException($"Unknown result: {result}")
        };
    }
}
