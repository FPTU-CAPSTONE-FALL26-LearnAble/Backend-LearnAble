using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LearnAble.BE.Services.Implementations;
public sealed class ExamAttendanceWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExamAttendanceWorker> _logger;
    public ExamAttendanceWorker(IServiceScopeFactory scopeFactory, ILogger<ExamAttendanceWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Start immediately to catch up shifts that ended while the process was stopped.
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        try
        {
            do
            {
                try
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    var service = scope.ServiceProvider.GetRequiredService<IExamAttendanceFinalizationService>();
                    await service.FinalizeDueAsync(stoppingToken);
                }
                catch (Exception exception)when (exception is not OperationCanceledException)
                {
                    _logger.LogError(exception, "Attendance maintenance failed; the next pass will retry.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
        {
        // Normal host shutdown interrupts the timer and pending database calls.
        }
    }
}
