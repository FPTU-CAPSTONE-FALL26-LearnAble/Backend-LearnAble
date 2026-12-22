using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenCvSharp;
using OpenCvSharp.Dnn;
using SkiaSharp;

namespace LearnAble.BE.Services.Implementations;

public sealed class OpenCvFaceEmbeddingEngine(IOptions<FaceSignInSettings> settings,
    ILogger<OpenCvFaceEmbeddingEngine> logger) : IFaceEmbeddingEngine, IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private FaceDetectorYN? _detector;
    private Net? _recognizer;
    private bool _failed;
    public string ModelVersion => settings.Value.ModelVersion;
    public bool Available => !_failed && File.Exists(settings.Value.DetectionModelPath) && File.Exists(settings.Value.RecognitionModelPath);

    public Task<FaceImageResult> ExtractAsync(byte[] image, bool loginFrame, CancellationToken ct) => ExtractCoreAsync(image, loginFrame, true, ct);
    public async Task<string?> CheckPhotoAsync(byte[] image, CancellationToken ct) => (await ExtractCoreAsync(image, false, false, ct)).FaceCheck;

    private async Task<FaceImageResult> ExtractCoreAsync(byte[] image, bool loginFrame, bool embed, CancellationToken ct)
    {
        if (!Available) throw FaceSignInException.Unavailable();
        using var data = SKData.CreateCopy(image);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.Info.Width is < 1 or > 4096 || codec.Info.Height is < 1 or > 4096 ||
            loginFrame && (codec.EncodedFormat != SKEncodedImageFormat.Jpeg || codec.Info.Width > 640 || codec.Info.Height > 480))
            return new("NoFace", null);
        await _gate.WaitAsync(ct);
        try
        {
            if (_detector is null || _recognizer is null)
            {
                try
                {
                    _detector = FaceDetectorYN.Create(settings.Value.DetectionModelPath, "", new Size(640, 480), 0.9f)
                        ?? throw FaceSignInException.Unavailable();
                    _recognizer = Net.ReadNetFromONNX(settings.Value.RecognitionModelPath);
                    // Bound native inference threads; all requests share this model instance.
                    Cv2.SetNumThreads(1);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _failed = true;
                    logger.LogWarning("Face models could not be loaded ({ErrorType}).", ex.GetType().Name);
                    throw FaceSignInException.Unavailable();
                }
            }
            ct.ThrowIfCancellationRequested();
            using var source = DecodeImage(image);
            if (source.Empty()) return new("NoFace", null);
            var scale = Math.Min(640d / source.Width, 480d / source.Height);
            var size = new Size(Math.Max(1, (int)(source.Width * scale)), Math.Max(1, (int)(source.Height * scale)));
            using var resized = new Mat(); Cv2.Resize(source, resized, size);
            using var canvas = new Mat(480, 640, MatType.CV_8UC3, Scalar.Black);
            using (var region = new Mat(canvas, new Rect(0, 0, size.Width, size.Height))) resized.CopyTo(region);
            using var faces = new Mat(); _detector.Detect(canvas, faces);
            if (faces.Rows == 0) return new("NoFace", null);
            if (faces.Rows != 1) return new("MultipleFaces", null);
            if (faces.At<float>(0, 2) < 48 || faces.At<float>(0, 3) < 48) return new("TooSmall", null);
            if (!embed) return new("Ok", null);
            var landmarks = Enumerable.Range(0, 5).Select(i =>
                new Point2d(faces.At<float>(0, 4 + i * 2), faces.At<float>(0, 5 + i * 2))).ToArray();
            using var transform = SimilarityTransform(landmarks);
            using var aligned = new Mat(); Cv2.WarpAffine(canvas, aligned, transform, new Size(112, 112));
            // SFace preprocessing: BGR to RGB, scale 1, zero mean, 112x112 (OpenCV FaceRecognizerSF).
            using var blob = CvDnn.BlobFromImage(aligned, 1, new Size(112, 112), Scalar.All(0), true, false);
            _recognizer.SetInput(blob);
            using var feature = _recognizer.Forward();
            if (feature.Total() != FaceVectorMath.Dimensions) throw FaceSignInException.Unavailable();
            using var flattened = feature.Reshape(1, 1);
            var vector = Enumerable.Range(0, FaceVectorMath.Dimensions).Select(i => flattened.At<float>(0, i)).ToArray();
            return new("Ok", FaceVectorMath.Normalize(vector));
        }
        catch (OpenCVException)
        {
            // Do not expose native errors or treat a broken model as a usable login.
            throw FaceSignInException.Unavailable();
        }
        finally { _gate.Release(); }
    }

    private static Mat SimilarityTransform(Point2d[] source)
    {
        Point2d[] target = [new(38.2946, 51.6963), new(73.5318, 51.5014), new(56.0252, 71.7366), new(41.5493, 92.3655), new(70.7299, 92.2041)];
        var sx = source.Average(p => p.X); var sy = source.Average(p => p.Y);
        var tx = target.Average(p => p.X); var ty = target.Average(p => p.Y);
        double denominator = 0, dot = 0, cross = 0;
        for (var i = 0; i < 5; i++)
        {
            var x = source[i].X - sx; var y = source[i].Y - sy;
            var u = target[i].X - tx; var v = target[i].Y - ty;
            denominator += x * x + y * y; dot += x * u + y * v; cross += x * v - y * u;
        }
        if (denominator < 1e-10) throw new OpenCVException("Invalid landmarks.");
        var a = dot / denominator; var b = cross / denominator;
        var matrix = new Mat(2, 3, MatType.CV_64FC1);
        matrix.Set(0, 0, a); matrix.Set(0, 1, -b); matrix.Set(0, 2, tx - a * sx + b * sy);
        matrix.Set(1, 0, b); matrix.Set(1, 1, a); matrix.Set(1, 2, ty - b * sx - a * sy);
        return matrix;
    }
    private static Mat DecodeImage(byte[] bytes)
    {
        try { return Cv2.ImDecode(bytes, ImreadModes.Color); }
        catch (OpenCVException) { return new Mat(); }
    }
    public void Dispose() { _detector?.Dispose(); _recognizer?.Dispose(); _gate.Dispose(); }
}
