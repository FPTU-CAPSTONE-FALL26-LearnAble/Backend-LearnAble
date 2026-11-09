using LearnAble.BE.Repositories.Extensions;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Extensions;

public static class AudioGenerationServiceCollectionExtensions
{
    /// <summary>TTS client, question audio queue, progress API and, when Tts:Enabled is true, the background worker.</summary>
    public static IServiceCollection AddLearnAbleAudioGeneration(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddLearnAbleAudioGenerationPersistence(configuration);
        services.AddOptions<TtsSettings>().Bind(configuration.GetSection(TtsSettings.SectionName))
            .Validate(settings => settings.IsValid(),
                "Tts settings are invalid: BaseUrl must be an absolute http(s) URL and timeouts, attempts and delays must be positive.")
            .ValidateOnStart();
        services.AddHttpClient<ITtsClient, TtsClient>((provider, client) =>
        {
            var settings = provider.GetRequiredService<IOptions<TtsSettings>>().Value;
            if (Uri.TryCreate(settings.BaseUrl?.Trim().TrimEnd('/') + "/", UriKind.Absolute, out var baseAddress))
            {
                client.BaseAddress = baseAddress;
            }

            // TtsClient applies per-call timeouts (long for synthesis, short for health probes).
            client.Timeout = Timeout.InfiniteTimeSpan;
        });
        services.AddScoped<IQuestionAudioGenerationScheduler, QuestionAudioGenerationScheduler>();
        services.AddScoped<IQuestionAudioGenerationService, QuestionAudioGenerationService>();
        services.AddScoped<AudioGenerationProcessor>();
        if (configuration.GetValue<bool>($"{TtsSettings.SectionName}:{nameof(TtsSettings.Enabled)}"))
        {
            services.AddHostedService<AudioGenerationWorker>();
        }

        return services;
    }
}
