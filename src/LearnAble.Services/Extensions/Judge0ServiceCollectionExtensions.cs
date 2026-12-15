using LearnAble.BE.Services.Coding;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Extensions;

public static class Judge0ServiceCollectionExtensions
{
    public static IServiceCollection AddLearnAbleJudge0(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<Judge0Settings>().Bind(configuration.GetSection(Judge0Settings.SectionName))
            .Validate(settings => settings.IsValid(), "Enabled Judge0 requires an HTTPS URL, an auth token and a timeout between 1 and 60 seconds.")
            .ValidateOnStart();

        services.AddHttpClient<IJudge0Client, Judge0Client>((provider, client) =>
            {
                var settings = provider.GetRequiredService<IOptions<Judge0Settings>>().Value;
                if (settings.Enabled)
                {
                    client.BaseAddress = new Uri(settings.BaseUrl.TrimEnd('/') + "/");
                }

                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                MaxConnectionsPerServer = 1
            })
            .RemoveAllLoggers();

        services.AddScoped<CodingJobService>();
        services.AddScoped<CodingQuestionService>();
        services.AddScoped<CodingProcessor>();
        services.AddSingleton<CodingLanguageRegistry>();
        services.AddOptions<CodingMessagingOptions>().Bind(configuration.GetSection("Judge0:Messaging"))
            .Validate(x => x.Provider is "Database" or "RabbitMq", "Coding messaging provider must be Database or RabbitMq.").ValidateOnStart();
        if (configuration.GetValue<bool>("Judge0:Enabled"))
        {
            if (configuration.GetValue<string>("Judge0:Messaging:Provider") == "RabbitMq") services.AddHostedService<CodingRabbitWorker>();
            else services.AddHostedService<CodingWorker>();
        }

        return services;
    }
}
