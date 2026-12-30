namespace PodajDalej.Infrastructure.Photos;

/// <summary>
/// Settings from the "PhotoStorage" section of appsettings.json or environment variables.
/// </summary>
public sealed class PhotoStorageOptions
{
    /// <summary>Address used by the API, e.g. http://rustfs:9000 inside Docker.</summary>
    public string Endpoint { get; set; } = "";

    /// <summary>Address of the same storage used by the browser, e.g. http://localhost:9000.</summary>
    public string PublicEndpoint { get; set; } = "";

    public string Bucket { get; set; } = "";
    public string Region { get; set; } = "";
    public string AccessKey { get; set; } = "";
    public string SecretKey { get; set; } = "";
    public int UrlLifetimeSeconds { get; set; }
}
