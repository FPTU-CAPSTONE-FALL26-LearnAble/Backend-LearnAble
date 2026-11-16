using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
namespace LearnAble.BE.Services.Implementations;

public sealed class ExamSignalWorker(IServiceScopeFactory scopes, TimeProvider time, IOptions<ExamSignalSettings> settings,
    ILogger<ExamSignalWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!settings.Value.Enabled)
        {
            return;
        }
        var healthySince = time.GetUtcNow();
        var previous = healthySince;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.Value.PollIntervalSeconds));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var now = time.GetUtcNow();
                if (now - previous > TimeSpan.FromSeconds(settings.Value.PollIntervalSeconds * 3))
                {
                    healthySince = now;
                }
                previous = now;
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<IExamSignalService>().ProcessAsync(healthySince, stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    healthySince = time.GetUtcNow();
                    logger.LogError("Signal maintenance failed ({ErrorType}); baseline reset.", exception.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
