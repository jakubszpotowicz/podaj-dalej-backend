namespace PodajDalej.Application.Abstractions;

/// <summary>
/// Storage for photo files. The database keeps only the key (file name in the storage).
/// </summary>
public interface IPhotoStorage
{
    /// <summary>Creates the bucket (main folder for photos) if it does not exist yet.</summary>
    Task EnsureReadyAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default);

    Task DeleteAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a temporary link that lets a browser download the photo. The storage does not know
    /// about offers, so check that the user may see the photo before calling this method.
    /// </summary>
    string CreateTemporaryUrl(string key);
}
