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
        services.AddScoped<IFaceSignInRepository, FaceSignInRepository>();
        services.AddScoped<IFaceEmbeddingRepository, FaceEmbeddingRepository>();
        services.AddScoped<IDatabaseHealthProbe, DatabaseHealthProbe>();
        services.AddScoped<IExamPaperScenarioRepository, ExamPaperScenarioRepository>();
        services.AddScoped<IUniversityContactRepository, UniversityContactRepository>();
        services.AddScoped<ILocalTtsRepository, LocalTtsRepository>();
        services.AddSingleton<ILocalTtsStorage>(sp => sp.GetRequiredService<S3ObjectStorage>());
        services.AddScoped<IUserShortcutRepository, UserShortcutRepository>();
        services.AddScoped<IPracticeRepository, PracticeRepository>();
        services.AddScoped<IPracticeSelfPacedRepository, PracticeRepository>();
        services.AddScoped<ICodingRepository, CodingRepository>();
        services.AddScoped<ICodingReviewRepository, CodingReviewRepository>();
        services.AddScoped<ICodingWorkerRepository, CodingWorkerRepository>();
        services.AddScoped<IPracticeMaintenanceRepository, PracticeMaintenanceRepository>();
        services.AddScoped<IExamMonitoringRepository, ExamMonitoringRepository>();
        services.AddScoped<IExamReportRepository, ExamReportRepository>();
        services.AddScoped<IAccountImportRepository, AccountImportRepository>();
        services.AddScoped<ICredentialMailRepository, CredentialMailRepository>();
        services.AddScoped<IUserPhotoRepository, UserPhotoRepository>();
        services.AddSingleton<IUserPhotoStorage>(sp => sp.GetRequiredService<S3ObjectStorage>());
        services.AddScoped<IExamRoomRealtimeAccessRepository, ExamRoomRealtimeAccessRepository>();
        services.AddScoped<IExamSignalRepository, ExamSignalRepository>();
        services.AddScoped<IIntegrityReviewQueryRepository, IntegrityReviewQueryRepository>();
        services.AddScoped<IExamIntegrityRepository, ExamIntegrityRepository>();
        services.AddScoped<IExamActivityRepository, ExamActivityRepository>();
        services.AddScoped<IExamActivityMaintenanceRepository, ExamActivityMaintenanceRepository>();
        services.AddScoped<IProctoringRecordingRepository, ProctoringRecordingRepository>();
        services.AddScoped<IProctoringMaintenanceRepository, ProctoringMaintenanceRepository>();
        services.AddOptions<ProctoringStorageSettings>().Configure(settings =>
        {
            settings.BucketName = configuration["AWS_S3_BUCKET"] ?? "learnanble";
            settings.Prefix = (configuration["AWS_S3_PROCTORING_PREFIX"] ?? "proctoring").Trim().Trim('/');
            settings.Region = configuration["AWS_REGION"] ?? "ap-southeast-2";
            settings.LocalRootPath = configuration["Storage:LocalRootPath"] ?? "storage-local";
        }).Validate(settings => !string.IsNullOrWhiteSpace(settings.BucketName) && settings.Prefix.Length <= 200 &&
            settings.Prefix.Split('/').All(part => part.Length > 0 && part != "." && part != ".." && part.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_')),
            "Proctoring bucket and prefix are invalid.").ValidateOnStart();
        if (string.Equals(configuration["Storage:Provider"], "Local", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IProctoringRecordingStorage, LocalProctoringRecordingStorage>();
        }
        else
        {
            services.AddSingleton<IProctoringRecordingStorage, S3ProctoringRecordingStorage>();
        }
        var connection = DatabaseConnectionSettings.Create(configuration["DB_HOST"], configuration["DB_PORT"], configuration["DB_NAME"], configuration["DB_USER"], configuration["DB_PASSWORD"], configuration["DB_SSL_MODE"]);
        services.AddOptions<ExamSealingSettings>().Configure(o =>
        {
            o.Provider = configuration["ExamSealing:Provider"] ?? "Kms";
            o.KmsKeyId = configuration["ExamSealing:KmsKeyId"] ?? "";
            o.ActiveKeyId = configuration["ExamSealing:ActiveKeyId"] ?? "";
            foreach (var key in configuration.GetSection("ExamSealing:Keys").GetChildren())
            {
                if (!string.IsNullOrWhiteSpace(key.Value))
                {
                    o.Keys.Add(key.Key, key.Value);
                }
            }
        }).Validate(o => o.IsValid(),
            "ExamSealing configuration is invalid. Choose Kms or ServerKey; ServerKey requires an active key ID and Base64-encoded 32-byte keys.").ValidateOnStart();
        services.AddScoped<IExamShiftLifecycleRepository, ExamShiftLifecycleRepository>();
        services.AddScoped<IExamShiftAllocationRepository, ExamShiftAllocationRepository>();
        services.AddScoped<IExamPaperVersionRepository, ExamPaperVersionRepository>();
        services.AddSingleton<IExamPackageStorage, S3ExamPackageStorage>();
        services.AddSingleton<KmsExamKeyProtector>();
        services.AddSingleton<ServerExamKeyProtector>();
        services.AddSingleton<IExamKeyProtector>(sp => new ConfiguredExamKeyProtector(
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ExamSealingSettings>>(),
            sp.GetRequiredService<KmsExamKeyProtector>(), sp.GetRequiredService<ServerExamKeyProtector>()));
        services.AddSingleton<IExamPackageCipher, ExamPackageCipher>();
        services.AddDbContext<LearnAbleDbContext>(options => options.UseNpgsql(connection));
        services.AddScoped<IExamAssetCleanupRepository, ExamAssetCleanupRepository>();
        services.AddScoped<IDesktopReleaseRepository, DesktopReleaseRepository>();
        services.AddSingleton<IDesktopReleaseStorage>(sp => sp.GetRequiredService<S3ObjectStorage>());
        services.AddScoped<IAuthenticationRepository<AppUser>, AuthenticationRepository<AppUser>>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IGoogleAuthRepository, GoogleAuthRepository>();
        services.AddScoped<IAccountSecurityRepository, AccountSecurityRepository>();
        services.AddScoped<IStaffAcademicRepository, StaffAcademicRepository>();
        services.Configure<S3StorageSettings>(options =>
        {
            options.Region = configuration["AWS_REGION"] ?? "ap-southeast-2";
        });
        services.AddSingleton<S3ObjectStorage>();
        services.AddSingleton<IQuestionImageStorage>(sp => sp.GetRequiredService<S3ObjectStorage>());
        services.AddSingleton<IAudioObjectStorage>(sp => sp.GetRequiredService<S3ObjectStorage>());
        services.AddSingleton<IMaterialObjectStorage>(sp => sp.GetRequiredService<S3ObjectStorage>());
        services.AddSingleton<IExamObjectStorage>(sp => sp.GetRequiredService<S3ObjectStorage>());
        services.AddScoped<IExamRoomOperationRepository, ExamRoomOperationRepository>();
        services.AddScoped<IExamAttendanceFinalizationRepository, ExamAttendanceFinalizationRepository>();
        services.AddScoped<IExamAttemptRepository, ExamAttemptRepository>();
        services.AddScoped<IExamResultRepository, ExamResultRepository>();
        services.AddScoped<IResultReleaseRepository, ResultReleaseRepository>();
        services.AddScoped<IResultReleaseWorkerRepository, ResultReleaseWorkerRepository>();
        services.AddScoped<IExamSchedulingRepository, ExamSchedulingRepository>();
        services.AddScoped<IExamScheduleBulkRepository, ExamScheduleBulkRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IExamTimeExtensionRepository, ExamTimeExtensionRepository>();
        services.AddScoped<IInvigilationAvailabilityRepository, InvigilationAvailabilityRepository>();
        services.AddScoped<IExamAuthoringRepository, ExamAuthoringRepository>();
        services.AddScoped<IExamTypeRepository, ExamTypeRepository>();
        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ICurrentUserRepository, CurrentUserRepository>();
        services.AddScoped<IUniversityRepository, UniversityRepository>();
        services.AddScoped<IDepartmentRepository, DepartmentRepository>();
        services.AddScoped<IMajorRepository, MajorRepository>();
        services.AddScoped<ICurriculumRepository, CurriculumRepository>();
        services.AddScoped<ICurriculumImportRepository, CurriculumImportRepository>();
        services.AddScoped<ISubjectRepository, SubjectRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<ISemesterRepository, SemesterRepository>();
        services.AddScoped<ILecturerProfileRepository, LecturerProfileRepository>();
        services.AddScoped<IStudentProfileRepository, StudentProfileRepository>();
        services.AddScoped<IQuestionImageRepository, QuestionImageRepository>();
        services.AddScoped<IQuestionRepository, QuestionRepository>();
        services.AddScoped<IQuestionImportRepository, QuestionImportRepository>();
        services.AddScoped<IExamStudentImportRepository, ExamStudentImportRepository>();
        services.AddScoped<IGestureConfigurationRepository, GestureConfigurationRepository>();
        services.AddScoped<IQuestionOptionRepository, QuestionOptionRepository>();
        services.AddScoped<ILearningMaterialRepository, LearningMaterialRepository>();
        services.AddScoped<IAssistantRepository, AssistantRepository>();
        return services;
    }
}
