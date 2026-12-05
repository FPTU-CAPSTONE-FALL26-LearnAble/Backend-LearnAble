using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LearnAble.BE.Services.Implementations;

public sealed class CredentialEmailWorker(IServiceScopeFactory scopes, ILogger<CredentialEmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var worked = false;
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    worked = await scope.ServiceProvider.GetRequiredService<CredentialEmailProcessor>().ProcessAsync(stoppingToken);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                { logger.LogWarning("Credential email worker will retry ({ErrorType}).", e.GetType().Name); }
                if (!worked) { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
