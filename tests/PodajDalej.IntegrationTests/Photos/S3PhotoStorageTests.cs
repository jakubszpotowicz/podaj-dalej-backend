using System.Net;
using DotNet.Testcontainers.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PodajDalej.Application.Abstractions;
using PodajDalej.Infrastructure.Photos;
using Xunit;

namespace PodajDalej.IntegrationTests.Photos;

/// <summary>
/// Proof of concept from US-006: checks every S3 operation we use on a real RustFS.
/// The bucket is created when the API starts.
/// </summary>
public sealed class S3PhotoStorageTests(ApiFixture api)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly IPhotoStorage _storage = api.Services.GetRequiredService<IPhotoStorage>();

    [Theory]
    [InlineData("photo.jpg", "image/jpeg")]
    [InlineData("photo.png", "image/png")]
    [InlineData("photo.webp", "image/webp")]
    public async Task Save_LetsBrowserDownloadSameFileFromTemporaryUrl(string fileName, string contentType)
    {
        var key = $"{Guid.NewGuid()}/{fileName}";
        var original = await SaveFileAsync(_storage, key, fileName, contentType);

        using var browser = new HttpClient();
        var response = await browser.GetAsync(_storage.CreateTemporaryUrl(key), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(original, await response.Content.ReadAsByteArrayAsync(Token));
    }

    [Fact]
    public async Task Photo_IsNotAvailableWithoutValidSignature()
    {
        var key = $"{Guid.NewGuid()}.jpg";
        await SaveFileAsync(_storage, key, "photo.jpg", "image/jpeg");
        var url = new Uri(_storage.CreateTemporaryUrl(key));

        using var browser = new HttpClient();
        var withoutSignature = await browser.GetAsync(url.GetLeftPart(UriPartial.Path), Token);
        // A link to one photo must not open another one.
        var otherPhoto = await browser.GetAsync(url.AbsoluteUri.Replace(key, "inne.jpg"), Token);

        Assert.Equal(HttpStatusCode.Forbidden, withoutSignature.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, otherPhoto.StatusCode);
    }

    [Fact]
    public async Task TemporaryUrl_StopsWorkingAfterItsLifetime()
    {
        using var storage = CreateStorage(options => options.UrlLifetimeSeconds = 2);
        var key = $"{Guid.NewGuid()}.jpg";
        await SaveFileAsync(storage, key, "photo.jpg", "image/jpeg");
        var url = storage.CreateTemporaryUrl(key);

        using var browser = new HttpClient();
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(url, Token)).StatusCode);
        await Task.Delay(TimeSpan.FromSeconds(4), Token);

        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync(url, Token)).StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesFile()
    {
        var key = $"{Guid.NewGuid()}.jpg";
        await SaveFileAsync(_storage, key, "photo.jpg", "image/jpeg");

        await _storage.DeleteAsync(key, Token);

        using var browser = new HttpClient();
        var response = await browser.GetAsync(_storage.CreateTemporaryUrl(key), Token);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Files_SurviveNewContainerWithSameVolume()
    {
        await using var volume = new VolumeBuilder().Build();
        await volume.CreateAsync(Token);
        byte[] original;

        await using (var first = RustFsContainer.Create(volume))
        {
            await first.StartAsync(Token);
            using var storage = CreateStorage(options => options.Endpoint = RustFsContainer.GetAddress(first));
            await storage.EnsureReadyAsync(Token);
            original = await SaveFileAsync(storage, "trwale.jpg", "photo.jpg", "image/jpeg");
        }

        await using var second = RustFsContainer.Create(volume);
        await second.StartAsync(Token);
        using var newStorage = CreateStorage(options => options.PublicEndpoint = RustFsContainer.GetAddress(second));

        using var browser = new HttpClient();
        Assert.Equal(original, await browser.GetByteArrayAsync(newStorage.CreateTemporaryUrl("trwale.jpg"), Token));
    }

    private static async Task<byte[]> SaveFileAsync(
        IPhotoStorage storage, string key, string fileName, string contentType)
    {
        var bytes = await File.ReadAllBytesAsync(
            Path.Combine(AppContext.BaseDirectory, "Photos", "Files", fileName), Token);
        await storage.SaveAsync(key, new MemoryStream(bytes), contentType, Token);
        return bytes;
    }

    /// <summary>Storage with the settings of the API, but with one of them changed.</summary>
    private S3PhotoStorage CreateStorage(Action<PhotoStorageOptions> change)
    {
        var settings = api.Services.GetRequiredService<IOptions<PhotoStorageOptions>>().Value;
        var copy = new PhotoStorageOptions
        {
            Endpoint = settings.Endpoint,
            PublicEndpoint = settings.PublicEndpoint,
            Bucket = settings.Bucket,
            Region = settings.Region,
            AccessKey = settings.AccessKey,
            SecretKey = settings.SecretKey,
            UrlLifetimeSeconds = settings.UrlLifetimeSeconds
        };
        change(copy);
        return new S3PhotoStorage(Options.Create(copy));
    }
}
