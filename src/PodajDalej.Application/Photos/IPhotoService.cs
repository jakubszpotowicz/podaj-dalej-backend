namespace PodajDalej.Application.Photos;

/// <summary>
/// Photos of items. An offer keeps only the photo IDs returned by UploadAsync.
/// </summary>
public interface IPhotoService
{
    const int MaxPhotosPerOffer = 8;
    const int MaxFileBytes = 10 * 1024 * 1024;

    /// <summary>Checks, cleans and saves the photos. When one of them is wrong, none is saved.</summary>
    Task<PhotoUploadResult> UploadAsync(
        Guid ownerId, IReadOnlyList<PhotoFile> files, CancellationToken cancellationToken = default);

    /// <summary>Tells if this user uploaded this photo. Check it before adding the photo to an offer.</summary>
    Task<bool> ExistsAsync(Guid ownerId, Guid photoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates temporary links. Call it only for offers that the current user is allowed to see.
    /// </summary>
    PhotoLinks CreateLinks(Guid ownerId, Guid photoId);

    Task DeleteAsync(Guid ownerId, Guid photoId, CancellationToken cancellationToken = default);
}

public sealed record PhotoFile(string Name, long Length, Stream Content);

public sealed record PhotoLinks(Guid Id, string Url, string ThumbnailUrl);

/// <summary>Error is a message for the user. It is null when the upload succeeded.</summary>
public sealed record PhotoUploadResult(IReadOnlyList<PhotoLinks> Photos, string? Error = null);
