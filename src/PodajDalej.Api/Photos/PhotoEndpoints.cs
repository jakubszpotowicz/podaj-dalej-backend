using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using PodajDalej.Api.Auth;
using PodajDalej.Application.Photos;

namespace PodajDalej.Api.Photos;

public sealed record PhotoResponse(string Id, string Url, string ThumbnailUrl);

public static class PhotoEndpoints
{
    // All photos at the maximum size and 1 MB for the rest of the form.
    private const int MaxRequestBytes = (IPhotoService.MaxPhotosPerOffer * IPhotoService.MaxFileBytes) + (1024 * 1024);

    public static void MapPhotoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/photos", UploadAsync)
            .RequireAuthorization()
            .DisableAntiforgery() // Not needed: the user is recognised by a header, not by a cookie.
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .WithTags("Photos")
            .WithName("UploadPhotos")
            .WithSummary("Zapisuje od 1 do 8 zdjęć i zwraca ich ID.")
            .WithDescription("Pole formularza: photos. JPEG, PNG lub WebP, każde do 10 MB. Metadane EXIF są usuwane. "
                + "ID zdjęć podaje się potem przy publikacji oferty. Linki działają 5 minut.")
            .Produces<PhotoResponse[]>()
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized)
            .WithExample(new[]
            {
                new
                {
                    id = "7c9e6679-7425-40de-944b-e07fc1f90ae7",
                    url = "http://localhost:9000/photos/...",
                    thumbnailUrl = "http://localhost:9000/photos/..."
                }
            }, StatusCodes.Status200OK)
            .WithExample(new
            {
                title = "Popraw błędy w formularzu.",
                status = 400,
                errors = new { photos = new[] { "Dodaj od 1 do 8 zdjęć." } }
            }, StatusCodes.Status400BadRequest);
    }

    private static async Task<IResult> UploadAsync(
        IFormFileCollection photos,
        ClaimsPrincipal user,
        IPhotoService photoService,
        CancellationToken cancellationToken)
    {
        var files = photos.Select(file => new PhotoFile(file.FileName, file.Length, file.OpenReadStream())).ToList();
        var result = await photoService.UploadAsync(user.GetUserId(), files, cancellationToken);

        return result.Error is null
            ? Results.Ok(result.Photos.Select(photo =>
                new PhotoResponse(photo.Id.ToString(), photo.Url, photo.ThumbnailUrl)))
            : Results.ValidationProblem(new Dictionary<string, string[]> { ["photos"] = [result.Error] });
    }
}
