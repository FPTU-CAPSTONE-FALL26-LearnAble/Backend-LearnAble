using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class FaceEmbeddingProcessor(IFaceEmbeddingRepository repository, IUserPhotoStorage storage,
    IFaceEmbeddingEngine engine, IFaceVectorProtector protector, IOptions<FaceSignInSettings> settings, TimeProvider time,
    ILogger<FaceEmbeddingProcessor> logger)
{
    public async Task<int> RunAsync(CancellationToken ct)
    {
        await repository.PurgeAsync(time.GetUtcNow(), settings.Value.RetentionDays, ct);
        if (!engine.Available) return 0;
        var pending = await repository.PendingAsync(engine.ModelVersion, settings.Value.PolicyVersion, time.GetUtcNow(), ct);
        foreach (var work in pending)
        {
            try
            {
                var bytes = await storage.ReadPhotoAsync(work.Bucket, work.ObjectKey, ct);
                try
                {
                    var result = await engine.ExtractAsync(bytes, false, ct);
                    var encrypted = result.Vector is null ? null : protector.Protect(work.UserId, work.PhotoRevision,
                        work.ConsentRevision, engine.ModelVersion, result.Vector);
                    await repository.StoreAsync(work, engine.ModelVersion, encrypted, time.GetUtcNow(), ct);
                }
                finally { System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes); }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (FaceSignInException) { throw; }
            catch (Exception ex)
            {
                logger.LogWarning("A face photo could not be processed; continuing the batch ({ErrorType}).", ex.GetType().Name);
                await repository.StoreAsync(work, engine.ModelVersion, null, time.GetUtcNow(), ct, retry: true);
            }
        }
        return pending.Count;
    }
}

public sealed class FaceEmbeddingWorker(IServiceScopeFactory scopes, ILogger<FaceEmbeddingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var processed = await scope.ServiceProvider.GetRequiredService<FaceEmbeddingProcessor>().RunAsync(stoppingToken);
                if (processed == 20) continue;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                // Never log photo bytes, vector data, storage URLs or exception payloads.
                logger.LogWarning("Face embedding processing will retry ({ErrorType}).", ex.GetType().Name);
            }
            try { await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
