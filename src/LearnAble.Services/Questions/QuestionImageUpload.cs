using System.Security.Cryptography;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Settings;
using SkiaSharp;

namespace LearnAble.BE.Services.Questions;

public static class QuestionImageUpload
{
    public static async Task<NormalizedQuestionImage> ReadAsync(string fileName, Stream input, CancellationToken cancellationToken)
    {
        fileName = Path.GetFileName(fileName.Replace('\\', '/'));
        Require(fileName.Length is > 0 and <= 255, "INVALID_IMAGE_NAME", "Use a file name of 1..255 characters.");
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        Require(extension is ".jpg" or ".jpeg" or ".png" or ".webp", "INVALID_IMAGE_FORMAT", "Upload a JPEG, PNG or WebP image.");
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int count;
        while ((count = await input.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + count > QuestionImageSettings.MaxFileBytes)
            {
                throw new QuestionImageException(QuestionImageError.TooLarge, "IMAGE_TOO_LARGE", "An image must not exceed 5 MB.");
            }
            await buffer.WriteAsync(chunk.AsMemory(0, count), cancellationToken);
        }
        Require(buffer.Length > 0, "INVALID_IMAGE", "The image is empty.");
        using var data = SKData.CreateCopy(buffer.ToArray());
        using var codec = SKCodec.Create(data);
        Require(codec is not null, "INVALID_IMAGE", "The file is not a supported, decodable image.");
        var info = codec!.Info;
        Require(info.Width is > 0 and <= 8192 && info.Height is > 0 and <= 8192 && (long)info.Width * info.Height <= 20000000,
            "INVALID_IMAGE_DIMENSIONS", "Use an image up to 8192 pixels per side and 20 megapixels.");
        var format = codec.EncodedFormat;
        Require((format == SKEncodedImageFormat.Jpeg && extension is ".jpg" or ".jpeg") ||
            (format == SKEncodedImageFormat.Png && extension == ".png") || (format == SKEncodedImageFormat.Webp && extension == ".webp"),
            "INVALID_IMAGE_FORMAT", "The actual image format must match its extension.");
        Require(codec.FrameCount <= 1, "ANIMATED_IMAGE_NOT_SUPPORTED", "Use a static image.");
        using var colorSpace = SKColorSpace.CreateSrgb();
        using var decoded = new SKBitmap(new SKImageInfo(info.Width, info.Height, SKColorType.Bgra8888, SKAlphaType.Premul, colorSpace));
        Require(codec.GetPixels(decoded.Info, decoded.GetPixels()) == SKCodecResult.Success,
            "INVALID_IMAGE", "The image cannot be fully decoded.");
        var transpose = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        using var normalized = new SKBitmap(new SKImageInfo(transpose ? info.Height : info.Width, transpose ? info.Width : info.Height, SKColorType.Bgra8888, SKAlphaType.Premul, colorSpace));
        using (var canvas = new SKCanvas(normalized))
        {
            canvas.Clear(SKColors.Transparent);
            var matrix = codec.EncodedOrigin switch
            {
                SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, info.Width, 0, 1, 0, 0, 0, 1),
                SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, info.Width, 0, -1, info.Height, 0, 0, 1),
                SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, info.Height, 0, 0, 1),
                SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightTop => new SKMatrix(0, -1, info.Height, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, info.Height, -1, 0, info.Width, 0, 0, 1),
                SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, info.Width, 0, 0, 1),
                _ => SKMatrix.Identity
            };
            canvas.SetMatrix(matrix);
            canvas.DrawBitmap(decoded, 0, 0);
        }
        using var image = SKImage.FromBitmap(normalized);
        using var encoded = image.Encode(format, 90);
        Require(encoded is not null && encoded.Size <= QuestionImageSettings.MaxFileBytes,
            "IMAGE_TOO_LARGE", "The normalized image exceeds 5 MB or cannot be encoded.");
        var bytes = encoded!.ToArray();
        var contentType = format switch { SKEncodedImageFormat.Jpeg => "image/jpeg", SKEncodedImageFormat.Png => "image/png", _ => "image/webp" };
        return new(bytes, fileName, contentType, format == SKEncodedImageFormat.Jpeg ? "jpg" : extension.TrimStart('.'),
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), normalized.Width, normalized.Height);
    }

    private static void Require(bool condition, string code, string message)
    {
        if (!condition)
        {
            throw new QuestionImageException(QuestionImageError.InvalidRequest, code, message);
        }
    }
}
