using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using PodajDalej.Application.Abstractions;

namespace PodajDalej.Infrastructure.Photos;

/// <summary>
/// Keeps photos in RustFS, which understands the same commands as Amazon S3.
/// </summary>
public sealed class S3PhotoStorage : IPhotoStorage, IDisposable
{
    private readonly PhotoStorageOptions _settings;
    private readonly AmazonS3Client _client;

    // The address is a part of the signature, so links for the browser need the public address.
    private readonly AmazonS3Client _publicClient;

    public S3PhotoStorage(IOptions<PhotoStorageOptions> options)
    {
        _settings = options.Value;
        _client = CreateClient(_settings.Endpoint);
        _publicClient = CreateClient(_settings.PublicEndpoint);
    }

    public async Task EnsureReadyAsync(CancellationToken cancellationToken = default)
    {
        var buckets = await _client.ListBucketsAsync(cancellationToken);
        if (buckets.Buckets?.Any(bucket => bucket.BucketName == _settings.Bucket) != true)
        {
            await _client.PutBucketAsync(_settings.Bucket, cancellationToken);
        }
    }

    public async Task SaveAsync(
        string key,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        await _client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = _settings.Bucket,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false // Whoever opened the stream closes it.
        }, cancellationToken);
    }

    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            await _client.GetObjectMetadataAsync(_settings.Bucket, key, cancellationToken);
            return true;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken = default) =>
        await _client.DeleteObjectAsync(_settings.Bucket, key, cancellationToken);

    public string CreateTemporaryUrl(string key) =>
        // Only calculates a signature, does not connect to the storage.
        _publicClient.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = _settings.Bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.AddSeconds(_settings.UrlLifetimeSeconds),
            Protocol = _settings.PublicEndpoint.StartsWith("https", StringComparison.OrdinalIgnoreCase)
                ? Protocol.HTTPS
                : Protocol.HTTP
        });

    public void Dispose()
    {
        _client.Dispose();
        _publicClient.Dispose();
    }

    private AmazonS3Client CreateClient(string address) => new(
        new BasicAWSCredentials(_settings.AccessKey, _settings.SecretKey),
        new AmazonS3Config
        {
            ServiceURL = address,
            AuthenticationRegion = _settings.Region,
            ForcePathStyle = true // http://host/bucket/key instead of http://bucket.host/key
        });
}
