using LearnAble.BE.API.Tenancy;
using LearnAble.BE.Services.Extensions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using LearnAble.BE.API.Authentication;

namespace LearnAble.BE.API.Extensions;
public static class ServiceRegistrationExtensions
{
    public static IServiceCollection AddLearnAbleServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<IUniversityAccessContext, HttpUniversityContext>();
        services.AddScoped<IMaterialAccessContext, HttpMaterialAccessContext>();
        services.AddScoped<IQuestionAccessContext, HttpQuestionAccessContext>();
        services.AddLearnAbleBusinessServices(configuration);
        services.AddLearnAbleJudge0(configuration);
        services.AddOptions<GoogleAuthSettings>().Bind(configuration.GetSection("GoogleAuth"))
            .Validate(settings => !settings.Enabled ||
                (!string.IsNullOrWhiteSpace(settings.ClientId) &&
                    settings.ClientId.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal)),
                "Configure GoogleAuth:ClientId when Google sign-in is enabled.")
            .ValidateOnStart();
        services.AddSingleton<IGoogleIdTokenValidator, GoogleIdTokenValidator>();
        return services;
    }
}
