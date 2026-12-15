using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
namespace LearnAble.BE.Services.Implementations;

public sealed class AccountImportWorker(IServiceScopeFactory scopes, ILogger<AccountImportWorker> logger,
    Microsoft.Extensions.Options.IOptions<LearnAble.BE.Services.Settings.AccountImportMessagingOptions> messaging) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var lastPurge = DateTimeOffset.MinValue;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var worked = false;
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var processor = scope.ServiceProvider.GetRequiredService<IAccountImportProcessor>();
                    if (DateTimeOffset.UtcNow - lastPurge > TimeSpan.FromMinutes(1))
                    {
                        await processor.PurgeAsync(stoppingToken); lastPurge = DateTimeOffset.UtcNow;
                    }
                    if (!messaging.Value.UsesRabbitMq) worked = await processor.ProcessNextAsync(stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogWarning("Account import worker failed ({ErrorType}); queued jobs remain persisted.", exception.GetType().Name);
                }
                if (!worked) { await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
