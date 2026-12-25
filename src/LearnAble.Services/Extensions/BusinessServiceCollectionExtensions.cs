using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using LearnAble.BE.Repositories.Extensions;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Tenancy;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;

namespace LearnAble.BE.Services.Extensions;
public static class BusinessServiceCollectionExtensions
{
    public static IServiceCollection AddLearnAbleBusinessServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddLearnAbleRepositories(configuration);
        services.AddOptions<FaceSignInSettings>().Bind(configuration.GetSection("FaceSignIn"))
            .Validate(x => x.IsValid(), "Face sign-in settings are invalid.").ValidateOnStart();
        services.AddSingleton<IFaceEmbeddingEngine, OpenCvFaceEmbeddingEngine>();
        services.AddSingleton<IFaceLivenessChecker, FaceLivenessChecker>();
        services.AddSingleton<IFaceInferencePool, FaceInferencePool>();
        services.AddScoped<IFaceSignInService, FaceSignInService>();
        services.AddScoped<FaceEmbeddingProcessor>(sp => new FaceEmbeddingProcessor(
            sp.GetRequiredService<LearnAble.BE.Repositories.Interfaces.IFaceEmbeddingRepository>(),
            sp.GetRequiredService<LearnAble.BE.Repositories.Interfaces.IUserPhotoStorage>(),
            sp.GetRequiredService<IFaceInferencePool>().BackgroundEmbedding, sp.GetRequiredService<IFaceVectorProtector>(),
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<FaceSignInSettings>>(), sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<FaceEmbeddingProcessor>>()));
        services.AddHostedService<FaceEmbeddingWorker>();
        services.AddHostedService<ExamAssetCleanupWorker>();
        services.AddScoped<IPracticeSelfPacedService, PracticeService>();
        services.AddScoped<IDesktopReleaseService, DesktopReleaseService>();
        services.AddScoped<IExamPaperScenarioService, ExamPaperScenarioService>();
        services.AddScoped<IUniversityContactService, UniversityContactService>();
        services.AddScoped<LearnAble.BE.Services.Coding.CodingReviewService>();
        services.AddScoped<ILocalTtsService, LocalTtsService>();
        services.AddOptions<LocalTtsSettings>().Bind(configuration.GetSection("LocalTts"))
            .Validate(s => s.ModelId.Length is > 0 and <= 100 && s.ModelVersion.Length is > 0 and <= 100 &&
                s.VoiceId.Length is > 0 and <= 100 && s.LeaseSeconds is >= 60 and <= 900 && s.MaxAttempts is >= 1 and <= 5 && s.HasValidQuestionVoices(),
                "Local TTS settings are invalid.").ValidateOnStart();
        services.AddOptions<ExamActivitySettings>().Bind(configuration.GetSection(ExamActivitySettings.SectionName))
            .Validate(settings => settings.IsValid(), "Exam activity settings are invalid.").ValidateOnStart();
        services.AddScoped<PracticeService>();
        services.AddScoped<IPracticeService>(provider =>
        {
            var practice = provider.GetRequiredService<PracticeService>();
            practice.WorkerUniversity = provider.GetRequiredService<CodingWorkerUniversity>();
            return practice;
        });
        services.AddHostedService<PracticeDeadlineWorker>();
        services.AddScoped<IExamMonitoringService, ExamMonitoringService>();
        services.AddScoped<IExamReportService, ExamReportService>();
        services.AddScoped<IAccountImportService, AccountImportService>();
        services.AddOptions<ResultReleaseMessagingOptions>().Bind(configuration.GetSection("ResultReleaseMessaging"))
            .Validate(x => x.Provider is "Database" or "RabbitMq", "Result release messaging provider must be Database or RabbitMq.")
            .Validate(x => string.IsNullOrWhiteSpace(x.FrontendUrl) || Uri.TryCreate(x.FrontendUrl, UriKind.Absolute, out var url) && url.Scheme == "https", "Result frontend URL must use HTTPS.").ValidateOnStart();
        services.AddScoped<ResultReleaseProcessor>();
        services.AddHostedService<ResultReleaseWorker>();
        services.AddScoped<ICredentialEmailService, CredentialEmailService>();
        services.AddScoped<PasswordRecoveryService>();
        services.AddScoped<CredentialEmailProcessor>();
        services.AddScoped<CredentialEmailManagementService>();
        services.AddSingleton<AmazonSesEmailSender>();
        services.AddSingleton<SmtpEmailSender>();
        services.AddSingleton<ICredentialEmailSender>(provider =>
            provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<CredentialEmailSettings>>().Value.Provider.Equals("Smtp", StringComparison.OrdinalIgnoreCase)
                ? provider.GetRequiredService<SmtpEmailSender>()
                : provider.GetRequiredService<AmazonSesEmailSender>());
        services.AddHostedService<CredentialEmailWorker>();
        services.AddOptions<CredentialEmailSettings>().Bind(configuration.GetSection("Email"))
            .Validate(x => x.IsValid(),
                "Email configuration is invalid.").ValidateOnStart();
        services.AddScoped<IUserPhotoService>(sp => new UserPhotoService(
            sp.GetRequiredService<LearnAble.BE.Repositories.Interfaces.IUserPhotoRepository>(), sp.GetRequiredService<IUniversityAccessContext>(),
            sp.GetRequiredService<LearnAble.BE.Repositories.Interfaces.IUserPhotoStorage>(),
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<UserPhotoSettings>>(), sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<IFaceInferencePool>().BackgroundEmbedding));
        services.AddOptions<UserPhotoSettings>().Configure(options =>
        {
            options.BucketName = configuration["AWS_S3_BUCKET"] ?? "learnanble";
            options.KeyPrefix = configuration["AWS_S3_USER_PHOTO_PREFIX"] ?? configuration["AWS_S3_STUDENT_PHOTO_PREFIX"] ?? "imgs/users";
        }).Validate(x => !string.IsNullOrWhiteSpace(x.BucketName) && !string.IsNullOrWhiteSpace(x.KeyPrefix) && x.KeyPrefix.Length <= 200).ValidateOnStart();
        services.AddScoped<IAccountImportProcessor, AccountImportProcessor>();
        services.AddHostedService<AccountImportWorker>();
        services.AddOptions<AccountImportMessagingOptions>().Bind(configuration.GetSection("AccountImports:Messaging"))
            .Validate(x => x.Provider is "Database" or "RabbitMq", "Account import messaging provider must be Database or RabbitMq.")
            .Validate(x => !x.UsesRabbitMq || !string.IsNullOrWhiteSpace(x.Host) && x.Port is > 0 and <= 65535 && !string.IsNullOrWhiteSpace(x.Username) && !string.IsNullOrWhiteSpace(x.Password), "RabbitMQ connection settings are required.")
            .ValidateOnStart();
        services.AddHostedService<AccountImportRabbitWorker>();
        services.AddSingleton<IExamReportFileWriter, ExamReportFileWriter>();
        services.AddOptions<ExamReportSettings>().Bind(configuration.GetSection("ExamReports"))
            .Validate(options => options.MaxEnrollments >= 1 && options.MaxEnrollments <= 50000 && options.MaxIncidents >= 1 && options.MaxIncidents <= 100000,
                "Invalid report row limits.").ValidateOnStart();
        services.AddScoped<IExamRoomRealtimeAccess, ExamRoomRealtimeAccess>();
        services.AddOptions<ExamSignalSettings>().Bind(configuration.GetSection("ExamSignals"))
            .Validate(options => options.LossThresholdSeconds >= 45 && options.LossThresholdSeconds <= 3600 && options.PollIntervalSeconds >= 5 && options.PollIntervalSeconds <= 60, "Invalid signal detection settings.").ValidateOnStart();
        services.AddScoped<IExamSignalService, ExamSignalService>();
        services.AddScoped<IIntegrityReviewBrowser, IntegrityReviewBrowser>();
        services.AddHostedService<ExamSignalWorker>();
        services.AddScoped<IExamIntegrityService, ExamIntegrityService>();
        services.AddScoped<IExamActivityService, ExamActivityService>();
        services.AddHostedService<ExamActivityMaintenanceWorker>();
        services.AddOptions<ProctoringSettings>().Bind(configuration.GetSection(ProctoringSettings.SectionName))
            .Validate(settings => settings.IsValid(), "Proctoring settings are invalid.").ValidateOnStart();
        services.AddScoped<IProctoringRecordingService, ProctoringRecordingService>();
        services.AddSingleton<IProctoringMediaVerifier, ProctoringMediaVerifier>();
        services.AddScoped<IProctoringMaintenanceService, ProctoringMaintenanceService>();
        // Retention continues even when new camera recording is disabled.
        services.AddHostedService<ProctoringMaintenanceWorker>();
        services.AddScoped<IUserShortcutService, UserShortcutService>();
        services.AddSingleton<IInputActionCatalog, LearnAble.BE.Services.Shortcuts.InputActionCatalog>();
        services.AddScoped<IExamShiftLifecycleService, ExamShiftLifecycleService>();
        services.AddScoped<IExamShiftAllocationService, ExamShiftAllocationService>();
        services.AddSingleton<IExamInvigilatorImportWorkbook, LearnAble.BE.Services.Exams.Import.ExamInvigilatorImportWorkbook>();
        services.Configure<SealedExamSettings>(settings => settings.Bucket = configuration["ExamSealing:Bucket"] ?? string.Empty);
        services.AddScoped<SealedExamPaperService>();
        services.AddScoped<ISealedExamPaperService>(sp => sp.GetRequiredService<SealedExamPaperService>());
        services.AddScoped<IExamSnapshotReader>(sp => sp.GetRequiredService<SealedExamPaperService>());
        services.AddScoped<CodingWorkerUniversity>();
        services.AddScoped<IUniversityContext>(provider => new RepositoryUniversityContext(provider.GetRequiredService<IUniversityAccessContext>())
        {
            WorkerUniversity = provider.GetRequiredService<CodingWorkerUniversity>()
        });
        services.Configure<S3AudioSettings>(options =>
        {
            options.BucketName = configuration["AWS_S3_BUCKET"] ?? "learnanble";
            options.Region = configuration["AWS_REGION"] ?? "ap-southeast-2";
            options.KeyPrefix = configuration["AWS_S3_AUDIO_PREFIX"] ?? "audio";
        });
        services.Configure<S3MaterialSettings>(options =>
        {
            options.BucketName = configuration["AWS_S3_BUCKET"] ?? "learnanble";
            options.KeyPrefix = configuration["AWS_S3_MATERIAL_PREFIX"] ?? "material";
        });
        services.AddOptions<QuestionImageSettings>().Configure(settings =>
        {
            settings.BucketName = configuration["AWS_S3_BUCKET"] ?? "learnanble";
            settings.KeyPrefix = (configuration["AWS_S3_QUESTION_IMAGE_PREFIX"] ?? "imgs/questions").Trim('/');
        }).Validate(settings => !string.IsNullOrWhiteSpace(settings.BucketName) && settings.KeyPrefix.Length <= 200 &&
            settings.KeyPrefix.Split('/').All(part => part.Length > 0 && part.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_')),
            "Question image bucket/prefix are invalid.").ValidateOnStart();
        services.AddScoped<IQuestionImageService, QuestionImageService>();
        services.AddScoped<IQuestionAudioService, QuestionAudioService>();
        services.Configure<S3ExamSettings>(options =>
        {
            options.BucketName = configuration["AWS_S3_BUCKET"] ?? "learnanble";
            options.KeyPrefix = configuration["AWS_S3_EXAM_PREFIX"] ?? "exam";
        });
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.AddOptions<MonitoringSettings>().Bind(configuration.GetSection("Monitoring"))
            .Validate(settings => settings.MinimumRequests > 0 &&
                double.IsFinite(settings.ErrorRatePercent) && settings.ErrorRatePercent is > 0 and <= 100 &&
                double.IsFinite(settings.AverageDurationMs) && settings.AverageDurationMs > 0,
                "Monitoring thresholds are invalid.").ValidateOnStart();
        services.AddSingleton<LearnAble.BE.Services.Monitoring.RequestMetrics>();
        services.AddScoped<IMonitoringService, MonitoringService>();
        services.AddScoped<IExamRoomOperationService, ExamRoomOperationService>();
        services.AddScoped<IExamAttendanceFinalizationService, ExamAttendanceFinalizationService>();
        services.AddHostedService<ExamAttendanceWorker>();
        services.AddScoped<IExamEntryService, ExamEntryService>();
        services.AddScoped<IExamAttemptStatusReader, ExamAttemptStatusReader>();
        services.AddScoped<ExamAttemptService>();
        services.AddScoped<IExamAttemptService>(sp => sp.GetRequiredService<ExamAttemptService>());
        services.AddScoped<IExamAttemptFinalizationService>(sp => sp.GetRequiredService<ExamAttemptService>());
        services.AddSingleton<IExamGradingEngine, LearnAble.BE.Services.Exams.ExamGradingEngine>();
        services.AddScoped<IExamResultService, ExamResultService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IExamTimeExtensionService, ExamTimeExtensionService>();
        services.AddScoped<IInvigilationAvailabilityService, InvigilationAvailabilityService>();
        services.AddScoped<IInvigilationSchedulingPolicy, InvigilationSchedulingPolicy>();
        services.AddScoped<IExamScheduleNotificationService, ExamScheduleNotificationService>();
        services.AddScoped<IExamSchedulingService, ExamSchedulingService>();
        services.AddSingleton<LearnAble.BE.Services.Exams.ExamScheduleAllocationPlanner>();
        services.AddScoped<IExamScheduleBulkService, ExamScheduleBulkService>();
        services.AddScoped<IExamTypeService, ExamTypeService>();
        services.AddScoped<IExamAuthoringService, ExamAuthoringService>();
        services.AddScoped<IExamSnapshotService, ExamSnapshotService>();
        services.AddScoped<IQuestionActivationService, QuestionActivationService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IAccountManagementService, AccountManagementService>();
        services.AddScoped<IStaffAcademicService, StaffAcademicService>();
        services.AddScoped<IUniversityService, UniversityService>();
        services.AddScoped<IQuestionService, QuestionService>();
        services.AddScoped<IQuestionCopyService, QuestionCopyService>();
        services.AddScoped<IQuestionImportService, QuestionImportService>();
        services.AddScoped<IExamStudentImportService, ExamStudentImportService>();
        services.AddScoped<IGestureConfigurationService, GestureConfigurationService>();
        services.AddSingleton<IGestureCatalog, LearnAble.BE.Services.Gestures.GestureCatalog>();
        services.AddSingleton<IExamStudentImportWorkbook, LearnAble.BE.Services.Exams.Import.ExamStudentImportWorkbook>();
        services.AddSingleton<IQuestionImportWorkbook, LearnAble.BE.Services.Questions.Import.QuestionImportWorkbook>();
        services.AddScoped<IQuestionOptionService, QuestionOptionService>();
        services.AddScoped<IDepartmentService, DepartmentService>();
        services.AddScoped<IMajorService, MajorService>();
        services.AddScoped<ICurriculumService, CurriculumService>();
        services.AddScoped<ICurriculumImportService, CurriculumImportService>();
        services.AddScoped<ISubjectService, SubjectService>();
        services.AddScoped<ITopicService, TopicService>();
        services.AddScoped<ISemesterService, SemesterService>();
        services.AddScoped<LearnAble.BE.Services.Materials.IPdfPageOcr, LearnAble.BE.Services.Materials.TesseractPdfPageOcr>();
        services.AddScoped<LearnAble.BE.Services.Materials.IImageOcr, LearnAble.BE.Services.Materials.TesseractPdfPageOcr>();
        services.AddScoped<ILearningMaterialService, LearningMaterialService>();
        services.AddScoped<ILecturerProfileService, LecturerProfileService>();
        services.AddScoped<IStudentProfileService, StudentProfileService>();
        services.Configure<JwtSettings>(configuration.GetSection("Jwt"));
        services.AddScoped<IJwtService, JwtService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IUserSessionValidator, UserSessionValidator>();
        services.AddLearnAbleAudioGeneration(configuration);
        services.AddLearningAssistant(configuration);
        return services;
    }
}
