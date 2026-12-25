using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenCvSharp;
using OpenCvSharp.Dnn;
using SkiaSharp;

namespace LearnAble.BE.Services.Implementations;

// Official MiniFASNetV2 export: 2.7 crop, 80x80 BGR float pixels [0,255], raw logits with live class 1.
public sealed class FaceLivenessChecker(IOptions<FaceSignInSettings> settings, IHostEnvironment environment,
    ILogger<FaceLivenessChecker> logger) : IFaceLivenessChecker, IFaceLivenessDiagnostics, IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private FaceDetectorYN? _detector;
    private Net? _model;
    private volatile bool _failed;
    public bool Available => !_failed && settings.Value.LivenessThreshold.HasValue &&
        File.Exists(settings.Value.LivenessModelPath) && File.Exists(settings.Value.DetectionModelPath) &&
        (environment.IsDevelopment() || settings.Value.LivenessCalibrationApproved);

    public async Task<FaceLivenessResult> CheckAsync(IReadOnlyList<byte[]> frames, CancellationToken ct) =>
        (await AssessAsync(frames, ct)).Result;

    public async Task<FaceLivenessAssessment> AssessAsync(IReadOnlyList<byte[]> frames, CancellationToken ct)
    {
        var version = settings.Value.LivenessModelVersion;
        if (!Available)
        {
            var demo = environment.IsDevelopment() && settings.Value.AllowUnverifiedLivenessInDevelopment &&
                string.IsNullOrWhiteSpace(settings.Value.LivenessModelPath);
            return new(demo ? FaceLivenessResult.NotChecked : FaceLivenessResult.Unavailable, null, version);
        }
        await _gate.WaitAsync(ct);
        try
        {
            _detector ??= FaceDetectorYN.Create(settings.Value.DetectionModelPath, "", new Size(640, 480), .9f);
            _model ??= Net.ReadNetFromONNX(settings.Value.LivenessModelPath);
            if (_detector is null) return new(FaceLivenessResult.Unavailable, null, version);
            Cv2.SetNumThreads(1);
            var scores = new List<double>();
            foreach (var frame in frames)
            {
                ct.ThrowIfCancellationRequested();
                if (frame.Length is < 1 or > 300 * 1024) continue;
                using var data = SKData.CreateCopy(frame); using var codec = SKCodec.Create(data);
                if (codec is null || codec.EncodedFormat != SKEncodedImageFormat.Jpeg ||
                    codec.Info.Width is < 1 or > 640 || codec.Info.Height is < 1 or > 480) continue;
                using var original = DecodeFrame(frame);
                if (original.Empty()) continue;
                var scale = Math.Min(640d / original.Width, 480d / original.Height);
                var size = new Size(Math.Max(1, (int)(original.Width * scale)), Math.Max(1, (int)(original.Height * scale)));
                using var resized = new Mat(); Cv2.Resize(original, resized, size);
                using var canvas = new Mat(480, 640, MatType.CV_8UC3, Scalar.Black);
                using (var region = new Mat(canvas, new Rect(0, 0, size.Width, size.Height))) resized.CopyTo(region);
                using var faces = new Mat(); _detector.Detect(canvas, faces);
                if (faces.Rows != 1 || faces.At<float>(0, 2) < 48 || faces.At<float>(0, 3) < 48) continue;
                var box = ContextBox(original.Width, original.Height, faces.At<float>(0, 0) / scale,
                    faces.At<float>(0, 1) / scale, faces.At<float>(0, 2) / scale, faces.At<float>(0, 3) / scale);
                using var patch = new Mat(original, box);
                using var blob = CvDnn.BlobFromImage(patch, 1, new Size(80, 80), Scalar.All(0), false, false);
                _model.SetInput(blob); using var output = _model.Forward();
                if (output.Total() != 3) return new(FaceLivenessResult.Unavailable, null, version);
                using var flat = output.Reshape(1, 1);
                scores.Add(LiveProbability([flat.At<float>(0, 0), flat.At<float>(0, 1), flat.At<float>(0, 2)]));
            }
            if (scores.Count == 0) return new(FaceLivenessResult.NotClear, null, version);
            var score = Median(scores);
            return new(score >= settings.Value.LivenessThreshold!.Value ? FaceLivenessResult.Passed : FaceLivenessResult.Failed, score, version);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _failed = true;
            logger.LogWarning("Liveness model unavailable ({ErrorType}).", ex.GetType().Name);
            return new(FaceLivenessResult.Unavailable, null, version);
        }
        finally { _gate.Release(); }
    }

    public static double LiveProbability(float[] logits)
    {
        if (logits.Length != 3 || logits.Any(x => !float.IsFinite(x))) throw new InvalidOperationException("Invalid liveness output.");
        var max = logits.Max(); var exp = logits.Select(x => Math.Exp(x - max)).ToArray();
        return exp[1] / exp.Sum();
    }
    private static Mat DecodeFrame(byte[] frame)
    {
        try { return Cv2.ImDecode(frame, ImreadModes.Color); }
        catch (OpenCVException) { return new Mat(); }
    }
    public static double Median(IEnumerable<double> scores)
    {
        var ordered = scores.Order().ToArray();
        if (ordered.Length == 0 || ordered.Any(x => !double.IsFinite(x) || x is < 0 or > 1)) throw new InvalidOperationException("Invalid liveness scores.");
        return ordered.Length % 2 == 1 ? ordered[ordered.Length / 2] : (ordered[ordered.Length / 2 - 1] + ordered[ordered.Length / 2]) / 2;
    }
    public static Rect ContextBox(int width, int height, double x, double y, double boxWidth, double boxHeight)
    {
        if (width < 2 || height < 2 || boxWidth <= 0 || boxHeight <= 0 ||
            !double.IsFinite(x + y + boxWidth + boxHeight)) throw new InvalidOperationException("Invalid face bounds.");
        var scale = Math.Min(2.7, Math.Min((height - 1) / boxHeight, (width - 1) / boxWidth));
        var w = boxWidth * scale; var h = boxHeight * scale;
        var left = Math.Clamp(x + boxWidth / 2 - w / 2, 0, Math.Max(0, width - 1 - w));
        var top = Math.Clamp(y + boxHeight / 2 - h / 2, 0, Math.Max(0, height - 1 - h));
        var right = Math.Min(width - 1, (int)(left + w)); var bottom = Math.Min(height - 1, (int)(top + h));
        return new Rect((int)left, (int)top, Math.Max(1, right - (int)left + 1), Math.Max(1, bottom - (int)top + 1));
    }
    public void Dispose() { _detector?.Dispose(); _model?.Dispose(); _gate.Dispose(); }
}
