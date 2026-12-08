using LearnAble.BE.Repositories.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LearnAble.BE.Services.Implementations;

public sealed class ExamAssetCleanupWorker(IServiceScopeFactory scopes, TimeProvider time,
    ILogger<ExamAssetCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try { await ProcessAsync(stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception ex) { logger.LogWarning("Exam asset cleanup pass failed ({ErrorType}).", ex.GetType().Name); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    public async Task ProcessAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IExamAssetCleanupRepository>();
        var storage = scope.ServiceProvider.GetRequiredService<IExamObjectStorage>();
        foreach (var row in await repository.DueAsync(time.GetUtcNow(), ct))
        {
            try
            {
                await storage.DeleteAsync(row.Bucket, row.ObjectKey, ct);
                await repository.CompleteAsync(row.Id, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                logger.LogWarning("Exam asset cleanup retry required for {CleanupId} ({ErrorType}).", row.Id, ex.GetType().Name);
                var minutes = Math.Min(60, Math.Pow(2, Math.Min(row.Attempts + 1, 6)));
                await repository.RetryAsync(row.Id, time.GetUtcNow().AddMinutes(minutes), ct);
            }
        }
    }
}
