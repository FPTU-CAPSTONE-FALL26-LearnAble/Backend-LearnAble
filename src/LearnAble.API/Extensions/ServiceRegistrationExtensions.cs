using LearnAble.BE.API.Tenancy;
using LearnAble.BE.Services.Extensions;
using LearnAble.BE.Services.Interfaces;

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
        return services;
    }
}
