using PodajDalej.Application.Abstractions;
using PodajDalej.Application.Photos;

namespace PodajDalej.Infrastructure.Photos;

public sealed class PhotoService(IPhotoStorage storage) : IPhotoService
{
    public async Task<PhotoUploadResult> UploadAsync(
        Guid ownerId,
        IReadOnlyList<PhotoFile> files,
        CancellationToken cancellationToken = default)
    {
        if (files.Count is 0 or > IPhotoService.MaxPhotosPerOffer)
        {
            return Fail($"Dodaj od 1 do {IPhotoService.MaxPhotosPerOffer} zdjęć.");
        }

        // 1. Check and prepare all photos before saving any of them.
        var photos = new List<ProcessedPhoto>();
        foreach (var file in files)
        {
            if (file.Length > IPhotoService.MaxFileBytes)
            {
                return Fail($"Zdjęcie „{file.Name}” jest za duże. Limit to 10 MB.");
            }

            using var buffer = new MemoryStream();
            await file.Content.CopyToAsync(buffer, cancellationToken);

            var photo = PhotoProcessor.Process(buffer.ToArray());
            if (photo is null)
            {
                return Fail($"Plik „{file.Name}” nie jest poprawnym zdjęciem JPEG, PNG lub WebP.");
            }

            photos.Add(photo);
        }

        // 2. Save them under random IDs, so files with the same name do not replace each other.
        var savedIds = new List<Guid>();
        try
        {
            foreach (var photo in photos)
            {
                var id = Guid.NewGuid();
                savedIds.Add(id);
                await SaveAsync(PhotoKey(ownerId, id), photo.Photo, photo.ContentType, cancellationToken);
                await SaveAsync(ThumbnailKey(ownerId, id), photo.Thumbnail, photo.ContentType, cancellationToken);
            }
        }
        catch
        {
            // Do not leave half of the photos behind. The request may be cancelled, so do not pass the token.
            foreach (var id in savedIds)
            {
                await DeleteAsync(ownerId, id, CancellationToken.None);
            }

            throw;
        }

        return new PhotoUploadResult([.. savedIds.Select(id => CreateLinks(ownerId, id))]);
    }

    public Task<bool> ExistsAsync(Guid ownerId, Guid photoId, CancellationToken cancellationToken = default) =>
        storage.ExistsAsync(PhotoKey(ownerId, photoId), cancellationToken);

    public PhotoLinks CreateLinks(Guid ownerId, Guid photoId) => new(
        photoId,
        storage.CreateTemporaryUrl(PhotoKey(ownerId, photoId)),
        storage.CreateTemporaryUrl(ThumbnailKey(ownerId, photoId)));

    public async Task DeleteAsync(Guid ownerId, Guid photoId, CancellationToken cancellationToken = default)
    {
        await storage.DeleteAsync(PhotoKey(ownerId, photoId), cancellationToken);
        await storage.DeleteAsync(ThumbnailKey(ownerId, photoId), cancellationToken);
    }

    // The owner is a part of the key, so nobody can use a photo uploaded by someone else.
    private static string PhotoKey(Guid ownerId, Guid photoId) => $"{ownerId}/{photoId}/photo";

    private static string ThumbnailKey(Guid ownerId, Guid photoId) => $"{ownerId}/{photoId}/thumbnail";

    private async Task SaveAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(content);
        await storage.SaveAsync(key, stream, contentType, cancellationToken);
    }

    private static PhotoUploadResult Fail(string error) => new([], error);
}
