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
            .Validate(s => s.TopK is >= 1 and <= 10 && s.MaxCandidateChunks is >= 1 and <= 5000 &&
                s.EmbeddingDimensions is >= 1 and <= 3072 && s.MaxOutputTokens is >= 128 and <= 4000 &&
                s.TimeoutSeconds is >= 1 and <= 120 && s.HistoryMessages is >= 1 and <= 12 &&
                s.MaxDailyTurns is >= 1 and <= 200 && s.MinimumSimilarity is >= -1 and <= 1 &&
                s.MinimumEvidenceChunks >= 1 && s.MinimumEvidenceChunks <= s.TopK && s.RetentionDays is >= 1 and <= 365 &&
                s.TrustedDomains.All(d => Uri.CheckHostName(d) == UriHostNameType.Dns && d.Contains('.') && !d.Contains('/') && !d.EndsWith(".local", StringComparison.OrdinalIgnoreCase)),
                "Invalid learning assistant limits or trusted domains.");
        services.AddSingleton<AssistantProviderCircuit>();
        services.AddHttpClient<OpenAiAssistantClient>().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<IAssistantModelClient>(sp => sp.GetRequiredService<OpenAiAssistantClient>());
        services.AddScoped<IExternalSearchService>(sp => sp.GetRequiredService<OpenAiAssistantClient>());
        services.AddScoped<IKnowledgeRetriever, CourseKnowledgeRetriever>();
        services.AddScoped<ILearningAssistantService, LearningAssistantService>();
        services.AddScoped<IAssistantSpeechService, AssistantSpeechService>();
        services.AddHostedService<AssistantRetentionWorker>();
        return services;
    }
}

