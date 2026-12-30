using ImageMagick;
using PodajDalej.Infrastructure.Photos;
using Xunit;

namespace PodajDalej.UnitTests.Photos;

public sealed class PhotoProcessorTests
{
    [Theory]
    [InlineData(MagickFormat.Jpeg, "image/jpeg")]
    [InlineData(MagickFormat.Png, "image/png")]
    [InlineData(MagickFormat.WebP, "image/webp")]
    public void Process_KeepsTypeAndRemovesLocation(MagickFormat format, string contentType)
    {
        var original = CreatePhoto(format, 800, 600, withLocation: true);
        Assert.NotNull(new MagickImage(original).GetExifProfile()?.GetValue(ExifTag.GPSLatitude));

        var result = PhotoProcessor.Process(original);

        Assert.NotNull(result);
        Assert.Equal(contentType, result.ContentType);
        foreach (var file in new[] { result.Photo, result.Thumbnail })
        {
            using var image = new MagickImage(file);
            Assert.Equal(format, image.Format);
            Assert.Empty(image.ProfileNames);
            Assert.DoesNotContain(image.AttributeNames, name => name.StartsWith("exif", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Theory]
    [InlineData(800, 600, 400, 300)]
    [InlineData(600, 800, 300, 400)]
    [InlineData(200, 100, 200, 100)]
    public void Process_MakesThumbnailWithLongerSideUpTo400(uint width, uint height, uint expectedWidth, uint expectedHeight)
    {
        var result = PhotoProcessor.Process(CreatePhoto(MagickFormat.Jpeg, width, height));

        AssertSize(result!.Photo, width, height);
        AssertSize(result.Thumbnail, expectedWidth, expectedHeight);
    }

    [Fact]
    public void Process_RotatesPhotoBeforeRemovingExif()
    {
        // A phone held upright saves a horizontal photo with the note "rotate me".
        using var image = new MagickImage(MagickColors.Teal, 800, 600);
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.Orientation, (ushort)6);
        image.SetProfile(exif);
        image.Orientation = Orientation.RightTop;
        var original = image.ToByteArray(MagickFormat.Jpeg);
        Assert.Equal(Orientation.RightTop, new MagickImage(original).Orientation);

        var result = PhotoProcessor.Process(original);

        AssertSize(result!.Photo, 600, 800);
    }

    [Fact]
    public void Process_RejectsOtherTypesAndDamagedFiles()
    {
        var jpeg = CreatePhoto(MagickFormat.Jpeg, 800, 600);

        Assert.Null(PhotoProcessor.Process([]));
        Assert.Null(PhotoProcessor.Process("to nie jest zdjecie"u8.ToArray()));
        Assert.Null(PhotoProcessor.Process(CreatePhoto(MagickFormat.Gif, 10, 10)));
        Assert.Null(PhotoProcessor.Process(jpeg[..20]));
    }

    [Fact]
    public void Process_RejectsImageWithTooManyPixels()
    {
        // One colour compresses very well: a small file, but over 50 million pixels.
        var png = CreatePhoto(MagickFormat.Png, 10_000, 5_001);
        Assert.True(png.Length < 1_000_000);

        Assert.Null(PhotoProcessor.Process(png));
    }

    private static byte[] CreatePhoto(MagickFormat format, uint width, uint height, bool withLocation = false)
    {
        using var image = new MagickImage(MagickColors.Teal, width, height);
        if (withLocation)
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.GPSLatitudeRef, "N");
            exif.SetValue(ExifTag.GPSLatitude, [new Rational(52), new Rational(13), new Rational(47)]);
            image.SetProfile(exif);
        }

        return image.ToByteArray(format);
    }

    private static void AssertSize(byte[] file, uint width, uint height)
    {
        using var image = new MagickImage(file);
        Assert.Equal((width, height), (image.Width, image.Height));
    }
}
