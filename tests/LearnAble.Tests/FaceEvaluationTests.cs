using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using LearnAble.BE.API.Security;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using Xunit.Abstractions;

namespace LearnAble.BE.Tests;

public sealed class FaceEvaluationFactAttribute : FactAttribute
{
    public FaceEvaluationFactAttribute(string variable)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(variable))) Skip = $"Set {variable} for this opt-in evaluation.";
    }
}

public sealed class FaceEvaluationTests(ITestOutputHelper output)
{
    private sealed class Host : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "evaluation";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    public sealed record Sample(string Id, string Label, string[] Frames);
    private sealed record EvaluationRow(string Id, string Label, double? Score, string Result, long Milliseconds);
    [FaceEvaluationFact("LEARNABLE_FACE_EVALUATION_MANIFEST")]
    public async Task EvaluateLivenessDatasetWithoutPersistingImages()
    {
        var manifest = Path.GetFullPath(Environment.GetEnvironmentVariable("LEARNABLE_FACE_EVALUATION_MANIFEST")!);
        var root = Path.GetDirectoryName(manifest)!;
        var models = Environment.GetEnvironmentVariable("LEARNABLE_FACE_TEST_MODELS")!;
        var threshold = double.Parse(Environment.GetEnvironmentVariable("LEARNABLE_FACE_EVALUATION_THRESHOLD")!, CultureInfo.InvariantCulture);
        Assert.InRange(threshold, double.Epsilon, 1);
        var settings = new FaceSignInSettings
        {
            DetectionModelPath = Path.Combine(models, "face_detection_yunet_2023mar.onnx"),
            LivenessModelPath = Environment.GetEnvironmentVariable("LEARNABLE_FACE_TEST_LIVENESS_MODEL")!,
            LivenessThreshold = threshold
        };
        using var checker = new FaceLivenessChecker(Options.Create(settings), new Host(), NullLogger<FaceLivenessChecker>.Instance);
        Assert.True(checker.Available);
        var samples = JsonSerializer.Deserialize<Sample[]>(await File.ReadAllTextAsync(manifest), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.NotEmpty(samples);
        var results = new List<EvaluationRow>();
        foreach (var sample in samples)
        {
            Assert.True(sample.Label is "Live" or "Print" or "Phone" or "Laptop" or "Replay");
            Assert.InRange(sample.Frames.Length, 3, 5);
            Assert.True(sample.Id.Length is > 0 and <= 64 && sample.Id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'));
            var frames = new List<byte[]>();
            try
            {
                foreach (var relative in sample.Frames)
                {
                    var path = Path.GetFullPath(Path.Combine(root, relative));
                    Assert.StartsWith(root + Path.DirectorySeparatorChar, path, StringComparison.OrdinalIgnoreCase);
                    Assert.InRange(new FileInfo(path).Length, 1, 300 * 1024);
                    frames.Add(await File.ReadAllBytesAsync(path));
                }
                var clock = Stopwatch.StartNew(); var result = await checker.AssessAsync(frames, default);
                Assert.NotEqual(LearnAble.BE.Services.DTOs.FaceLivenessResult.Unavailable, result.Result);
                results.Add(new(sample.Id, sample.Label, result.Score, result.Result.ToString(), clock.ElapsedMilliseconds));
            }
            finally { foreach (var frame in frames) System.Security.Cryptography.CryptographicOperations.ZeroMemory(frame); }
        }
        var destination = Environment.GetEnvironmentVariable("LEARNABLE_FACE_EVALUATION_OUTPUT")!;
        Assert.False(string.IsNullOrWhiteSpace(destination));
        Assert.Equal(".json", Path.GetExtension(destination).ToLowerInvariant());
        Assert.NotEqual(manifest, Path.GetFullPath(destination));
        await File.WriteAllTextAsync(destination, JsonSerializer.Serialize(new
        {
            settings.LivenessModelVersion,
            Threshold = threshold,
            CalibrationApproved = false,
            Results = results,
            Summary = results.GroupBy(r => r.Label).Select(g => new
            {
                Label = g.Key,
                Total = g.Count(),
                Accepted = g.Count(r => r.Result == "Passed"),
                Unclear = g.Count(r => r.Result == "NotClear"),
                AcceptanceRate = (double)g.Count(r => r.Result == "Passed") / g.Count()
            })
        }, new JsonSerializerOptions { WriteIndented = true }));
        output.WriteLine($"Evaluated {results.Count} samples; report contains sample IDs, labels, scores and timing only. Threshold approval remains manual.");
    }

    [FaceEvaluationFact("LEARNABLE_FACE_BENCHMARK")]
    public void MeasureSyntheticCandidateDecryptAndCompareCost()
    {
        var protector = new FaceVectorProtector(new EphemeralDataProtectionProvider());
        var random = new Random(71);
        float[] Vector() => FaceVectorMath.Normalize(Enumerable.Range(0, 128).Select(_ => (float)(random.NextDouble() - .5)).ToArray());
        var probe = Vector(); var photo = Guid.NewGuid(); var consent = Guid.NewGuid();
        foreach (var count in new[] { 100, 1000, 5000 })
        {
            var candidates = Enumerable.Range(0, count).Select(_ =>
            {
                var id = Guid.NewGuid(); return (Id: id, Encrypted: protector.Protect(id, photo, consent, "benchmark", Vector()));
            }).ToArray();
            var allocated = GC.GetAllocatedBytesForCurrentThread(); var clock = Stopwatch.StartNew();
            var best = -1d;
            foreach (var candidate in candidates)
                best = Math.Max(best, FaceVectorMath.Cosine(probe, protector.Unprotect(candidate.Id, photo, consent, "benchmark", candidate.Encrypted)));
            output.WriteLine($"Synthetic {count} candidates: decrypt+compare {clock.ElapsedMilliseconds} ms; allocated {(GC.GetAllocatedBytesForCurrentThread() - allocated) / 1024} KiB; best {best:F4}.");
            Assert.InRange(best, -1, 1);
        }
    }
}
