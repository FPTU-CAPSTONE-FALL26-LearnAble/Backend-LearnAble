using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class AssistantRetentionWorker(IServiceScopeFactory scopes, IOptions<LearningAssistantSettings> options,
    ILogger<AssistantRetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.RetentionCleanupEnabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<IAssistantRepository>();
                // Bound each sweep; subsequent hourly sweeps continue the backlog.
                for (var batch = 0; batch < 10; batch++)
                {
                    var deleted = await repository.PurgeExpiredAsync(DateTimeOffset.UtcNow.AddDays(-options.Value.RetentionDays), stoppingToken);
                    if (deleted < 100) break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception)
            {
                logger.LogWarning("Assistant retention cleanup failed; the next scheduled sweep will retry.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
