using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LearnAble.BE.Services.Extensions;

public static class LearningAssistantServiceCollectionExtensions
{
    public static IServiceCollection AddLearningAssistant(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LearningAssistantSettings>().Bind(configuration.GetSection("LearningAssistant"))
            .Configure(s => s.ApiKey = configuration["OPENAI_API_KEY"] ?? s.ApiKey)
            .Configure(s => s.RealtimeModel = configuration["OPENAI_REALTIME_MODEL"] ?? s.RealtimeModel)
            .Configure(s =>
            {
                var domains = configuration["LearningAssistant:TrustedDomainsCsv"];
                if (!string.IsNullOrWhiteSpace(domains))
                    s.TrustedDomains = domains.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            })
            .Validate(s => s.TopK is >= 1 and <= 10 && s.MaxCandidateChunks is >= 1 and <= 5000 &&
                s.EmbeddingDimensions is >= 1 and <= 3072 && s.MaxOutputTokens is >= 128 and <= 4000 &&
                s.TimeoutSeconds is >= 1 and <= 120 && s.HistoryMessages is >= 1 and <= 12 &&
                s.MaxDailyTurns is >= 1 and <= 10000 && s.MinimumSimilarity is >= -1 and <= 1 &&
                s.MinimumEvidenceChunks >= 1 && s.MinimumEvidenceChunks <= s.TopK && s.RetentionDays is >= 1 and <= 365 &&
                s.TrustedDomains.All(d => Uri.CheckHostName(d) == UriHostNameType.Dns && d.Contains('.') && !d.Contains('/') && !d.EndsWith(".local", StringComparison.OrdinalIgnoreCase)),
                "Invalid learning assistant limits or trusted domains.")
            .Validate(s => s.IndexingChunkCharacters is >= 200 and <= 4000 && s.IndexingChunkOverlap >= 0 &&
                s.IndexingChunkOverlap < s.IndexingChunkCharacters / 2 && s.IndexingMaxChunks is >= 1 and <= 1000 &&
                s.IndexingTimeoutSeconds is >= 10 and <= 300, "Invalid PDF indexing limits.");
        services.AddOptions<LearningAssistantSettings>()
            .Validate(s => s.RealtimeVadThreshold is >= 0 and <= 1 &&
                s.RealtimePrefixPaddingMs is >= 0 and <= 2000 &&
                s.RealtimeSilenceDurationMs is >= 100 and <= 2000,
                "Invalid realtime voice detection limits.")
            .Validate(s => !s.RealtimeEnabled || (!string.IsNullOrWhiteSpace(s.Model) &&
                !string.IsNullOrWhiteSpace(s.RealtimeModel) && s.RealtimeModel.Length <= 100 &&
                (s.RealtimeVoice is "alloy" or "ash" or "ballad" or "coral" or "echo" or "sage" or "shimmer" or "verse" or "marin" or "cedar")),
                "Configure the text model, realtime model and supported voice.");
        services.AddSingleton<AssistantProviderCircuit>();
        services.AddHttpClient<IAssistantRealtimeClient, OpenAiAssistantRealtimeClient>()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<IAssistantRealtimeService, AssistantRealtimeService>();
        services.AddHttpClient<OpenAiAssistantClient>().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<IAssistantModelClient>(sp => sp.GetRequiredService<OpenAiAssistantClient>());
        services.AddScoped<IExternalSearchService>(sp => sp.GetRequiredService<OpenAiAssistantClient>());
        services.AddScoped<IKnowledgeRetriever, CourseKnowledgeRetriever>();
        services.AddScoped<ILearningAssistantService, LearningAssistantService>();
        services.AddScoped<ILearningMaterialIndexService, LearningMaterialIndexService>();
        services.AddScoped<IAssistantSpeechService, AssistantSpeechService>();
        services.AddHostedService<AssistantRetentionWorker>();
        return services;
    }
}

