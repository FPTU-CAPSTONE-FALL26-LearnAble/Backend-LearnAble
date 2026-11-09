using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Audio;

/// <summary>Runs <see cref="AudioGenerationProcessor"/> while Tts:Enabled is true. Registered only when enabled.</summary>
public sealed class AudioGenerationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly TtsSettings _settings;
    private readonly ILogger<AudioGenerationWorker> _logger;

    public AudioGenerationWorker(IServiceScopeFactory scopes, IOptions<TtsSettings> settings, ILogger<AudioGenerationWorker> logger)
    {
        _scopes = scopes;
        _settings = settings.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("TTS audio generation worker started.");
        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan delay;
            try
            {
                // A scope per pass gives the typed HttpClient a fresh handler lease from the factory.
                await using var scope = _scopes.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<AudioGenerationProcessor>();
                var result = await processor.RunOnceAsync(stoppingToken);
                delay = result switch
                {
                    AudioGenerationPassResult.Processed => TimeSpan.Zero,
                    AudioGenerationPassResult.Unavailable => TimeSpan.FromSeconds(_settings.UnavailableDelaySeconds),
                    _ => TimeSpan.FromSeconds(_settings.PollIntervalSeconds)
                };
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // For example the database is unreachable. Keep the worker alive and try again later.
                _logger.LogError("TTS audio generation pass failed ({ErrorType}).", exception.GetType().Name);
                delay = TimeSpan.FromSeconds(_settings.UnavailableDelaySeconds);
            }

            if (delay > TimeSpan.Zero)
            {
                try
                {
                    await Task.Delay(delay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
