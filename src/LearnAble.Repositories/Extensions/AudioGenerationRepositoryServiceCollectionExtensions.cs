using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LearnAble.BE.Repositories.Extensions;

public static class AudioGenerationRepositoryServiceCollectionExtensions
{
    /// <summary>Registers TTS persistence and, for Storage:Provider=Local, replaces the S3 object storage.</summary>
    public static IServiceCollection AddLearnAbleAudioGenerationPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IQuestionAudioGenerationRepository, QuestionAudioGenerationRepository>();
        services.AddScoped<IAudioGenerationJobRepository>(provider =>
            new AudioGenerationJobRepository(provider.GetRequiredService<DbContextOptions<LearnAbleDbContext>>()));

        var storageProvider = configuration["Storage:Provider"];
        if (string.Equals(storageProvider, "Local", StringComparison.OrdinalIgnoreCase))
        {
            services.Configure<LocalStorageSettings>(options => options.RootPath = configuration["Storage:LocalRootPath"] ?? "storage-local");
            services.AddSingleton<LocalObjectStorage>();
            services.Replace(ServiceDescriptor.Singleton<IAudioObjectStorage>(sp => sp.GetRequiredService<LocalObjectStorage>()));
            services.Replace(ServiceDescriptor.Singleton<IMaterialObjectStorage>(sp => sp.GetRequiredService<LocalObjectStorage>()));
            services.Replace(ServiceDescriptor.Singleton<IExamObjectStorage>(sp => sp.GetRequiredService<LocalObjectStorage>()));
        }
        else if (!string.IsNullOrWhiteSpace(storageProvider) && !string.Equals(storageProvider, "S3", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Storage:Provider must be S3 or Local.");
        }

        return services;
    }
}
