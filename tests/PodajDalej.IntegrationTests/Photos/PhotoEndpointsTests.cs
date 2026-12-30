using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PodajDalej.Application.Photos;
using Xunit;

namespace PodajDalej.IntegrationTests.Photos;

public sealed class PhotoEndpointsTests(ApiFixture api)
{
    private const string Url = "/api/v1/photos";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly byte[] Jpeg = File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "Photos", "Files", "photo.jpg"));

    [Fact]
    public async Task Upload_ReturnsLinksToPhotosAndThumbnails()
    {
        var (client, userId) = await LogInAsync("zdjecia@example.com");

        // The same name twice: the second photo must not replace the first one.
        var response = await UploadAsync(client, ("rower.jpg", Jpeg), ("rower.jpg", Jpeg));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var photos = (await response.Content.ReadFromJsonAsync<JsonElement>(Token)).EnumerateArray().ToList();
        Assert.Equal(2, photos.Select(photo => photo.GetProperty("id").GetString()).Distinct().Count());

        using var browser = new HttpClient();
        using var scope = api.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IPhotoService>();
        foreach (var photo in photos)
        {
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(photo.GetProperty("url").GetString(), Token)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(photo.GetProperty("thumbnailUrl").GetString(), Token)).StatusCode);

            var id = photo.GetProperty("id").GetGuid();
            Assert.True(await service.ExistsAsync(userId, id, Token));
            Assert.False(await service.ExistsAsync(Guid.NewGuid(), id, Token)); // Another user.
        }
    }

    [Fact]
    public async Task Delete_RemovesPhotoAndThumbnail()
    {
        var (client, userId) = await LogInAsync("usuwanie@example.com");
        var response = await UploadAsync(client, ("rower.jpg", Jpeg));
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>(Token))[0].GetProperty("id").GetGuid();
        using var scope = api.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IPhotoService>();

        await service.DeleteAsync(userId, id, Token);

        Assert.False(await service.ExistsAsync(userId, id, Token));
        using var browser = new HttpClient();
        var thumbnail = await browser.GetAsync(service.CreateLinks(userId, id).ThumbnailUrl, Token);
        Assert.Equal(HttpStatusCode.NotFound, thumbnail.StatusCode);
    }

    [Fact]
    public async Task Upload_RejectsWrongFiles()
    {
        var (client, _) = await LogInAsync("zle-pliki@example.com");
        var nine = Enumerable.Repeat(("rower.jpg", Jpeg), 9).ToArray();
        var tooLarge = new byte[IPhotoService.MaxFileBytes + 1];

        await AssertErrorAsync("Dodaj od 1 do 8 zdjęć.", await UploadAsync(client, nine));
        await AssertErrorAsync("Zdjęcie „duze.jpg” jest za duże. Limit to 10 MB.",
            await UploadAsync(client, ("duze.jpg", tooLarge)));
        // A correct photo first: one wrong file rejects the whole request.
        await AssertErrorAsync("Plik „wirus.jpg” nie jest poprawnym zdjęciem JPEG, PNG lub WebP.",
            await UploadAsync(client, ("rower.jpg", Jpeg), ("wirus.jpg", "MZ program"u8.ToArray())));
    }

    [Fact]
    public async Task Upload_AcceptsEightPhotos()
    {
        var (client, _) = await LogInAsync("osiem@example.com");

        var response = await UploadAsync(client, [.. Enumerable.Repeat(("rower.jpg", Jpeg), 8)]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Upload_RequiresLogin()
    {
        var response = await UploadAsync(api.CreateClient(), ("rower.jpg", Jpeg));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<(HttpClient Client, Guid UserId)> LogInAsync(string email)
    {
        var userId = await api.CreateActiveUserAsync(email, Token);
        var client = api.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "haslo123" }, Token);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        return (client, Guid.Parse(userId));
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, params (string Name, byte[] Content)[] files)
    {
        using var form = new MultipartFormDataContent();
        foreach (var (name, content) in files)
        {
            form.Add(new ByteArrayContent(content), "photos", name);
        }
        return await client.PostAsync(Url, form, Token);
    }

    private static async Task AssertErrorAsync(string expected, HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal(expected, problem.GetProperty("errors").GetProperty("photos")[0].GetString());
    }
}
