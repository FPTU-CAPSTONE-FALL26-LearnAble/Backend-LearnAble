using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using LearnAble.BE.Repositories.Tenancy;

namespace LearnAble.BE.Repositories;
public partial class LearnAbleDbContext : DbContext
{
    public DbSet<ExamAssetCleanup> ExamAssetCleanups => Set<ExamAssetCleanup>();
    public DbSet<DesktopRelease> DesktopReleases => Set<DesktopRelease>();
    public LearnAbleDbContext(DbContextOptions<LearnAbleDbContext> options, IUniversityContext? universityContext = null) : base(options)
    {
        _universityContext = universityContext;
    }

    public DbSet<UniversityContactRequest> UniversityContactRequests => Set<UniversityContactRequest>();
    public DbSet<UniversityExamPolicy> UniversityExamPolicies => Set<UniversityExamPolicy>();
    public DbSet<CurriculumSubject> CurriculumSubjects => Set<CurriculumSubject>();
    public DbSet<UserShortcut> UserShortcuts => Set<UserShortcut>();
    public DbSet<GestureSetting> GestureSettings => Set<GestureSetting>();
    public DbSet<GestureBinding> GestureBindings => Set<GestureBinding>();
    public DbSet<InvigilationRegistrationPeriod> InvigilationPeriods => Set<InvigilationRegistrationPeriod>();
    public DbSet<InvigilationRegistrationSlot> InvigilationSlots => Set<InvigilationRegistrationSlot>();
    public DbSet<LecturerInvigilationAvailability> InvigilationAvailabilities => Set<LecturerInvigilationAvailability>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<UserNotification> UserNotifications => Set<UserNotification>();
    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<University> Universities => Set<University>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Major> Majors => Set<Major>();
    public DbSet<Curriculum> Curriculums => Set<Curriculum>();
    public DbSet<LecturerProfile> LecturerProfiles => Set<LecturerProfile>();
    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<LearningMaterial> LearningMaterials => Set<LearningMaterial>();
    public DbSet<MaterialSlide> MaterialSlides => Set<MaterialSlide>();
    public DbSet<SlideAudio> SlideAudios => Set<SlideAudio>();
    public DbSet<TtsGenerationJob> TtsGenerationJobs => Set<TtsGenerationJob>();
    public DbSet<TtsAgentRegistration> TtsAgentRegistrations => Set<TtsAgentRegistration>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<QuestionAudio> QuestionAudios => Set<QuestionAudio>();
    public DbSet<QuestionOptionAudio> QuestionOptionAudios => Set<QuestionOptionAudio>();
    public DbSet<QuestionAudioGeneration> QuestionAudioGenerations => Set<QuestionAudioGeneration>();
    public DbSet<ExamType> ExamTypes => Set<ExamType>();
    public DbSet<ExamSubject> ExamSubjects => Set<ExamSubject>();
    public DbSet<ExamPaper> ExamPapers => Set<ExamPaper>();
    public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ExamRoom> ExamRooms => Set<ExamRoom>();
    public DbSet<RoomSeat> RoomSeats => Set<RoomSeat>();
    public DbSet<ExamShift> ExamShifts => Set<ExamShift>();
    public DbSet<ExamSchedule> ExamSchedules => Set<ExamSchedule>();
    public DbSet<ExamEnrollment> ExamEnrollments => Set<ExamEnrollment>();
    public DbSet<InvigilatorAssignment> InvigilatorAssignments => Set<InvigilatorAssignment>();
    public DbSet<StudentExamSheet> StudentExamSheets => Set<StudentExamSheet>();
    public DbSet<ExamResult> ExamResults => Set<ExamResult>();
    public DbSet<ExamQuestionResult> ExamQuestionResults => Set<ExamQuestionResult>();
    public DbSet<ExamGradingAssignment> ExamGradingAssignments => Set<ExamGradingAssignment>();
    public DbSet<ProctoringRecording> ProctoringRecordings => Set<ProctoringRecording>();
    public DbSet<ProctoringRecordingSegment> ProctoringRecordingSegments => Set<ProctoringRecordingSegment>();
    public DbSet<QuestionImage> QuestionImages => Set<QuestionImage>();
    public DbSet<ExamAttemptIntegrityReview> ExamAttemptIntegrityReviews => Set<ExamAttemptIntegrityReview>();
    public DbSet<ExamAttemptIntegrityEvent> ExamAttemptIntegrityEvents => Set<ExamAttemptIntegrityEvent>();
    public DbSet<ExamActivitySession> ExamActivitySessions => Set<ExamActivitySession>();
    public DbSet<ExamActivityLog> ExamActivityLogs => Set<ExamActivityLog>();
    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
    public DbSet<AttemptQuestionSnapshot> AttemptQuestionSnapshots => Set<AttemptQuestionSnapshot>();
    public DbSet<AttemptAnswer> AttemptAnswers => Set<AttemptAnswer>();
    public DbSet<ExamOperation> ExamOperations => Set<ExamOperation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LearnAbleDbContext).Assembly);
        ConfigureUniversityFilters(modelBuilder);
    }
}
