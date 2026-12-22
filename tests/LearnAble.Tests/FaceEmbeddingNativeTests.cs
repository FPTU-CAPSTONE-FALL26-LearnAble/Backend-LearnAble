using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SkiaSharp;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class FaceModelsFactAttribute : FactAttribute
{
    public FaceModelsFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LEARNABLE_FACE_TEST_MODELS")))
            Skip = "Set LEARNABLE_FACE_TEST_MODELS to the local model directory with both ONNX models and the OpenCV lena.jpg test fixture.";
    }
}

public sealed class FaceEmbeddingNativeTests
{
    [FaceModelsFact]
    public async Task RealModelsDetectBlankAndProduceNormalizedStableSFaceVector()
    {
        var directory = Environment.GetEnvironmentVariable("LEARNABLE_FACE_TEST_MODELS")!;
        var settings = new FaceSignInSettings
        {
            DetectionModelPath = Path.Combine(directory, "face_detection_yunet_2023mar.onnx"),
            RecognitionModelPath = Path.Combine(directory, "face_recognition_sface_2021dec.onnx")
        };
        using var engine = new OpenCvFaceEmbeddingEngine(Options.Create(settings), NullLogger<OpenCvFaceEmbeddingEngine>.Instance);
        Assert.True(engine.Available);
        using var bitmap = new SKBitmap(640, 480); bitmap.Erase(SKColors.Gray);
        using var image = SKImage.FromBitmap(bitmap); using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, 80);
        Assert.Equal("NoFace", (await engine.ExtractAsync(encoded.ToArray(), true, default)).FaceCheck);
        var bytes = await File.ReadAllBytesAsync(Path.Combine(directory, "lena.jpg"));
        var first = await engine.ExtractAsync(bytes, false, default);
        var second = await engine.ExtractAsync(bytes, false, default);
        Assert.Equal("Ok", first.FaceCheck); Assert.NotNull(first.Vector); Assert.NotNull(second.Vector);
        Assert.Equal(128, first.Vector!.Length);
        Assert.InRange(first.Vector.Sum(x => (double)x * x), .999, 1.001);
        Assert.InRange(FaceVectorMath.Cosine(first.Vector, second.Vector!), .999, 1);
        Assert.Equal("Ok", await engine.CheckPhotoAsync(bytes, default));
    }
}
