using ImageMagick;

namespace PodajDalej.Infrastructure.Photos;

public sealed record ProcessedPhoto(byte[] Photo, byte[] Thumbnail, string ContentType);

/// <summary>
/// Checks a photo and prepares it for saving. Does not know anything about the storage.
/// </summary>
public static class PhotoProcessor
{
    private const uint ThumbnailSize = 400;

    // A tiny file can unpack to a huge image and use up all the memory.
    private const long MaxPixels = 50_000_000;

    /// <summary>Returns null when the file is not a correct JPEG, PNG or WebP.</summary>
    public static ProcessedPhoto? Process(byte[] file)
    {
        // 1. Recognise the type by the first bytes. The file name can lie.
        if (DetectFormat(file) is not { } format)
        {
            return null;
        }

        try
        {
            var settings = new MagickReadSettings { Format = format };

            // 2. Read only the size first, without unpacking the whole image.
            var info = new MagickImageInfo(file, settings);
            if ((long)info.Width * info.Height > MaxPixels)
            {
                return null;
            }

            using var image = new MagickImage(file, settings);

            // 3. Rotate the pixels first, because the rotation is saved in EXIF. Then remove EXIF
            // (it contains the location) and all other hidden data.
            image.AutoOrient();
            image.TransformColorSpace(ColorProfiles.SRGB);
            image.Strip();
            var photo = image.ToByteArray(format);

            // 4. Make the thumbnail: the longer side has 400 px, small photos are not enlarged.
            image.Resize(new MagickGeometry(ThumbnailSize, ThumbnailSize) { Greater = true });
            var thumbnail = image.ToByteArray(format);

            return new ProcessedPhoto(photo, thumbnail, GetContentType(format));
        }
        catch (MagickException)
        {
            return null; // Damaged file.
        }
    }

    private static MagickFormat? DetectFormat(ReadOnlySpan<byte> file)
    {
        if (file.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return MagickFormat.Jpeg;
        }

        if (file.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return MagickFormat.Png;
        }

        return file.Length > 12 && file.StartsWith("RIFF"u8) && file[8..].StartsWith("WEBP"u8)
            ? MagickFormat.WebP
            : null;
    }

    private static string GetContentType(MagickFormat format) => format switch
    {
        MagickFormat.Jpeg => "image/jpeg",
        MagickFormat.Png => "image/png",
        _ => "image/webp"
    };
}
