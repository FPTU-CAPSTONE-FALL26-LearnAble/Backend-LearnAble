using LearnAble.BE.API.Tenancy;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Storage;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LearnAble.BE.API.Extensions;
public static class ServiceRegistrationExtensions
{
    public static IServiceCollection AddLearnAbleServices(this IServiceCollection services, IConfiguration configuration)
    {
        // PostgreSQL persistence and application services.
        services.AddDbContext<LearnAbleDbContext>(options => options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));
        services.AddHttpContextAccessor();
        services.AddScoped<IUniversityContext, HttpUniversityContext>();
        services.AddScoped<IAuthenticationRepository<AppUser>, AuthenticationRepository<AppUser>>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.Configure<S3AudioSettings>(options =>
        {
            options.BucketName = configuration["AWS_S3_BUCKET"] ?? "learnanble";
            options.Region = configuration["AWS_REGION"] ?? "ap-southeast-2";
            options.KeyPrefix = configuration["AWS_S3_AUDIO_PREFIX"] ?? "audio";
        });
        services.Configure<S3StorageSettings>(options =>
        {
            options.Region = configuration["AWS_REGION"] ?? "ap-southeast-2";
        });
        services.AddSingleton<S3ObjectStorage>();
        services.AddSingleton<IAudioObjectStorage>(sp => sp.GetRequiredService<S3ObjectStorage>());
        services.AddSingleton<IMaterialObjectStorage>(sp => sp.GetRequiredService<S3ObjectStorage>());
        services.Configure<S3MaterialSettings>(options =>
        {
            options.BucketName = configuration["AWS_S3_BUCKET"] ?? "learnanble";
            options.KeyPrefix = configuration["AWS_S3_MATERIAL_PREFIX"] ?? "material";
        });
        services.AddScoped<IMaterialAccessContext, HttpMaterialAccessContext>();
        services.AddScoped<IQuestionAudioService, QuestionAudioService>();
        services.AddSingleton<IExamObjectStorage>(sp => sp.GetRequiredService<S3ObjectStorage>());
        services.Configure<S3ExamSettings>(options =>
        {
            options.BucketName = configuration["AWS_S3_BUCKET"] ?? "learnanble";
            options.KeyPrefix = configuration["AWS_S3_EXAM_PREFIX"] ?? "exam";
        });
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.AddScoped<IExamRoomOperationRepository, ExamRoomOperationRepository>();
        services.AddScoped<IExamRoomOperationService, ExamRoomOperationService>();
        services.AddScoped<IExamEntryService, ExamEntryService>();
        services.TryAddScoped<IExamAttemptStatusReader, UnavailableExamAttemptStatusReader>();
        services.AddScoped<IExamSchedulingRepository, ExamSchedulingRepository>();
        services.AddScoped<IExamSchedulingService, ExamSchedulingService>();
        services.AddScoped<IExamAuthoringRepository, ExamAuthoringRepository>();
        services.AddScoped<IExamTypeRepository, ExamTypeRepository>();
        services.AddScoped<IExamTypeService, ExamTypeService>();
        services.AddScoped<IExamAuthoringService, ExamAuthoringService>();
        services.AddScoped<IExamSnapshotService, ExamSnapshotService>();
        services.AddScoped<IQuestionActivationService, QuestionActivationService>();
        // Repository & Service DI (pattern 3-layer)
        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUniversityRepository, UniversityRepository>();
        services.AddScoped<IDepartmentRepository, DepartmentRepository>();
        services.AddScoped<IMajorRepository, MajorRepository>();
        services.AddScoped<ICurriculumRepository, CurriculumRepository>();
        services.AddScoped<ISubjectRepository, SubjectRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<ISemesterRepository, SemesterRepository>();
        services.AddScoped<ILecturerProfileRepository, LecturerProfileRepository>();
        services.AddScoped<IStudentProfileRepository, StudentProfileRepository>();
        services.AddScoped<IQuestionRepository, QuestionRepository>();
        services.AddScoped<IQuestionOptionRepository, QuestionOptionRepository>();
        services.AddScoped<ILearningMaterialRepository, LearningMaterialRepository>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IUniversityService, UniversityService>();
        services.AddScoped<IQuestionService, QuestionService>();
        services.AddScoped<IQuestionAccessContext, HttpQuestionAccessContext>();
        services.AddScoped<IQuestionOptionService, QuestionOptionService>();
        services.AddScoped<IDepartmentService, DepartmentService>();
        services.AddScoped<IMajorService, MajorService>();
        services.AddScoped<ICurriculumService, CurriculumService>();
        services.AddScoped<ISubjectService, SubjectService>();
        services.AddScoped<ITopicService, TopicService>();
        services.AddScoped<ISemesterService, SemesterService>();
        services.AddScoped<ILearningMaterialService, LearningMaterialService>();
        services.AddScoped<ILecturerProfileService, LecturerProfileService>();
        services.AddScoped<IStudentProfileService, StudentProfileService>();
        // Bind config Jwt from appsettings to JwtSettings
        services.Configure<JwtSettings>(configuration.GetSection("Jwt"));
        // Auth service DI
        services.AddScoped<IJwtService, JwtService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserSessionValidator, UserSessionValidator>();
        return services;
    }
}
