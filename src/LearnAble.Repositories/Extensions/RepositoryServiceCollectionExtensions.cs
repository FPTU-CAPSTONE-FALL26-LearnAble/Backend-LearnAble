using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Storage;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Extensions;
public static class RepositoryServiceCollectionExtensions
{
    public static IServiceCollection AddLearnAbleRepositories(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IUserShortcutRepository, UserShortcutRepository>();
        var connection = DatabaseConnectionSettings.Create(configuration["DB_HOST"], configuration["DB_PORT"], configuration["DB_NAME"], configuration["DB_USER"], configuration["DB_PASSWORD"], configuration["DB_SSL_MODE"]);
        services.Configure<ExamSealingSettings>(o =>
        {
            o.KmsKeyId = configuration["ExamSealing:KmsKeyId"] ?? "";
        });
        services.AddScoped<IExamShiftLifecycleRepository, ExamShiftLifecycleRepository>();
        services.AddScoped<IExamShiftAllocationRepository, ExamShiftAllocationRepository>();
        services.AddScoped<IExamPaperVersionRepository, ExamPaperVersionRepository>();
        services.AddSingleton<IExamPackageStorage, S3ExamPackageStorage>();
        services.AddSingleton<IExamKeyProtector, KmsExamKeyProtector>();
        services.AddSingleton<IExamPackageCipher, ExamPackageCipher>();
        services.AddDbContext<LearnAbleDbContext>(options => options.UseNpgsql(connection));
        services.AddScoped<IAuthenticationRepository<AppUser>, AuthenticationRepository<AppUser>>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IAccountSecurityRepository, AccountSecurityRepository>();
        services.AddScoped<IStaffAcademicRepository, StaffAcademicRepository>();
        services.Configure<S3StorageSettings>(options =>
        {
            options.Region = configuration["AWS_REGION"] ?? "ap-southeast-2";
        });
        services.AddSingleton<S3ObjectStorage>();
        services.AddSingleton<IAudioObjectStorage>(sp => sp.GetRequiredService<S3ObjectStorage>());
        services.AddSingleton<IMaterialObjectStorage>(sp => sp.GetRequiredService<S3ObjectStorage>());
        services.AddSingleton<IExamObjectStorage>(sp => sp.GetRequiredService<S3ObjectStorage>());
        services.AddScoped<IExamRoomOperationRepository, ExamRoomOperationRepository>();
        services.AddScoped<IExamAttendanceFinalizationRepository, ExamAttendanceFinalizationRepository>();
        services.AddScoped<IExamAttemptRepository, ExamAttemptRepository>();
        services.AddScoped<IExamResultRepository, ExamResultRepository>();
        services.AddScoped<IExamSchedulingRepository, ExamSchedulingRepository>();
        services.AddScoped<IExamScheduleBulkRepository, ExamScheduleBulkRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IExamTimeExtensionRepository, ExamTimeExtensionRepository>();
        services.AddScoped<IInvigilationAvailabilityRepository, InvigilationAvailabilityRepository>();
        services.AddScoped<IExamAuthoringRepository, ExamAuthoringRepository>();
        services.AddScoped<IExamTypeRepository, ExamTypeRepository>();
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
        services.AddScoped<IQuestionImportRepository, QuestionImportRepository>();
        services.AddScoped<IExamStudentImportRepository, ExamStudentImportRepository>();
        services.AddScoped<IGestureConfigurationRepository, GestureConfigurationRepository>();
        services.AddScoped<IQuestionOptionRepository, QuestionOptionRepository>();
        services.AddScoped<ILearningMaterialRepository, LearningMaterialRepository>();
        return services;
    }
}
