using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

// Separate model instances and gates. CPU and memory contention across lanes still require load testing.
public sealed class FaceInferencePool(IOptions<FaceSignInSettings> settings, IHostEnvironment environment,
    ILoggerFactory loggers) : IFaceInferencePool, IDisposable
{
    public IFaceEmbeddingEngine WebEmbedding { get; } = new OpenCvFaceEmbeddingEngine(settings, loggers.CreateLogger<OpenCvFaceEmbeddingEngine>());
    public IFaceLivenessChecker WebLiveness { get; } = new FaceLivenessChecker(settings, environment, loggers.CreateLogger<FaceLivenessChecker>());
    public IFaceEmbeddingEngine BackgroundEmbedding { get; } = new OpenCvFaceEmbeddingEngine(settings, loggers.CreateLogger<OpenCvFaceEmbeddingEngine>());
    public void Dispose()
    {
        ((IDisposable)WebEmbedding).Dispose(); ((IDisposable)WebLiveness).Dispose(); ((IDisposable)BackgroundEmbedding).Dispose();
    }
}
