using System.Diagnostics;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OpenCvSharp;
using Xunit;
using Xunit.Abstractions;

namespace LearnAble.BE.Tests;

public sealed class FaceLivenessNativeFactAttribute : FactAttribute
{
    public FaceLivenessNativeFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LEARNABLE_FACE_TEST_LIVENESS_MODEL")) ||
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LEARNABLE_FACE_TEST_MODELS")))
            Skip = "Provide the exported MiniFASNetV2 model and the YuNet/lena fixture directory to run native inference.";
    }
}
public sealed class FaceLivenessNativeTests(ITestOutputHelper output)
{
    private sealed class Host : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    [FaceLivenessNativeFact]
    public async Task RealOnnxRunsWithContextCropAndFailsClosedWhenUncalibratedInProduction()
    {
        var directory = Environment.GetEnvironmentVariable("LEARNABLE_FACE_TEST_MODELS")!;
        var settings = new FaceSignInSettings
        {
            DetectionModelPath = Path.Combine(directory, "face_detection_yunet_2023mar.onnx"),
            LivenessModelPath = Environment.GetEnvironmentVariable("LEARNABLE_FACE_TEST_LIVENESS_MODEL")!,
            LivenessThreshold = .8
        };
        var host = new Host();
        using var checker = new FaceLivenessChecker(Options.Create(settings), host, NullLogger<FaceLivenessChecker>.Instance);
        Assert.True(checker.Available);
        using (var net = OpenCvSharp.Dnn.Net.ReadNetFromONNX(settings.LivenessModelPath))
        using (var image = new Mat(80, 80, MatType.CV_8UC3, new Scalar(10, 100, 200)))
        using (var blob = OpenCvSharp.Dnn.CvDnn.BlobFromImage(image, 1, new Size(80, 80), Scalar.All(0), false, false))
        {
            net.SetInput(blob); using var logits = net.Forward(); Assert.Equal(3, logits.Total());
            using var flat = logits.Reshape(1, 1);
            using var manifest = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(Path.ChangeExtension(settings.LivenessModelPath, ".json")));
            var expected = manifest.RootElement.GetProperty("parityLogits").EnumerateArray().Select(x => x.GetDouble()).ToArray();
            for (var i = 0; i < 3; i++) Assert.InRange(Math.Abs(expected[i] - flat.At<float>(0, i)), 0, .001);
        }
        using var original = Cv2.ImRead(Path.Combine(directory, "lena.jpg"));
        using var resized = new Mat(original, new Rect(0, 0, 480, 480));
        var jpeg = resized.ImEncode(".jpg", new ImageEncodingParam(ImwriteFlags.JpegQuality, 100));
        using (var bytes = SkiaSharp.SKData.CreateCopy(jpeg))
        using (var codec = SkiaSharp.SKCodec.Create(bytes))
            output.WriteLine($"Fixture JPEG: {jpeg.Length} bytes; {codec?.Info.Width}x{codec?.Info.Height}; {codec?.EncodedFormat}.");
        using (var canvas = new Mat(480, 640, MatType.CV_8UC3, Scalar.Black))
        using (var region = new Mat(canvas, new Rect(0, 0, 480, 480)))
        using (var detector = FaceDetectorYN.Create(settings.DetectionModelPath, "", new Size(640, 480), .9f))
        using (var detected = new Mat())
        {
            using var decoded = Cv2.ImDecode(jpeg, ImreadModes.Color);
            decoded.CopyTo(region); detector!.Detect(canvas, detected);
            output.WriteLine($"Fixture detection: {detected.Rows} faces; box {(detected.Rows == 1 ? detected.At<float>(0, 2) : 0)}x{(detected.Rows == 1 ? detected.At<float>(0, 3) : 0)}.");
        }
        var watch = Stopwatch.StartNew();
        var assessment = await checker.AssessAsync([jpeg, jpeg, jpeg], default);
        output.WriteLine($"Model smoke test: {watch.ElapsedMilliseconds} ms; working set {Process.GetCurrentProcess().WorkingSet64 / 1048576} MiB; result {assessment.Result}; fixture live score {assessment.Score}.");
        Assert.True(assessment.Result is FaceLivenessResult.Passed or FaceLivenessResult.Failed);
        Assert.NotNull(assessment.Score); Assert.InRange(assessment.Score!.Value, 0, 1);
        // This digital sample verifies the protocol, not resistance to a photographed screen or paper.
        using var blank = new Mat(480, 640, MatType.CV_8UC3, Scalar.All(128));
        var empty = blank.ImEncode(".jpg");
        Assert.Equal(FaceLivenessResult.NotClear, (await checker.AssessAsync([empty, empty, empty], default)).Result);
        host.EnvironmentName = "Production";
        Assert.False(checker.Available);
        Assert.Equal(FaceLivenessResult.Unavailable, (await checker.AssessAsync([jpeg, jpeg, jpeg], default)).Result);
    }
}
