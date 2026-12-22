using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace LearnAble.BE.Repositories;
public partial class LearnAbleDbContext
{
    // No scope is reserved for explicit offline tooling and existing unit-test fixtures.
    // The HTTP application always registers IUniversityContext, including anonymous requests.
    private readonly IUniversityContext? _universityContext;
    private readonly Dictionary<(Type EntityType, Guid Id), Guid> _writeUniversityCache = new();
    private readonly Dictionary<Guid, Guid> _pendingQuestionTopics = new();
    private bool Unrestricted => _universityContext is null || _universityContext.IsSystemAdministrator;
    private Guid? CurrentUniversityId => _universityContext?.IsSystemAdministrator == true ? null : _universityContext?.UniversityId;
    private bool RestrictSourceQuestions => _universityContext?.EnforceQuestionOwnership == true;
    private Guid? SourceQuestionOwner => _universityContext?.Role == "Lecturer" ? _universityContext.UserId : null;
    private Guid? ShortcutOwnerId => _universityContext?.UserId;
    private bool Offline => _universityContext is null;
    private bool SystemAdministrator => _universityContext?.IsSystemAdministrator == true;

    private void ConfigureUniversityFilters(ModelBuilder builder)
    {
        builder.Entity<FaceSignInConsent>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.UniversityId == CurrentUniversityId));
        builder.Entity<FaceEmbedding>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.UniversityId == CurrentUniversityId));
        builder.Entity<FaceSignInTicket>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.UniversityId == CurrentUniversityId));
        builder.Entity<FaceSignInAttempt>().HasQueryFilter(e => Offline || (!SystemAdministrator && CurrentUniversityId != null && e.UniversityId == CurrentUniversityId));
        builder.Entity<ResultReleaseEvent>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.UniversityId == CurrentUniversityId));
        builder.Entity<ResultReleaseDelivery>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.Event.UniversityId == CurrentUniversityId));
        builder.Entity<CodingJobDispatch>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.Submission.UniversityId == CurrentUniversityId));
        builder.Entity<CredentialEmail>().HasQueryFilter(e => Offline);
        builder.Entity<UniversityContactRequest>().HasQueryFilter(e => Offline || SystemAdministrator);
        builder.Entity<MaterialSlide>().HasQueryFilter(e => Offline || e.Material.UniversityId == CurrentUniversityId);
        builder.Entity<SlideAudio>().HasQueryFilter(e => Offline || e.Slide.Material.UniversityId == CurrentUniversityId);
        builder.Entity<TtsGenerationJob>().HasQueryFilter(e => Offline || e.Audio.Slide.Material.UniversityId == CurrentUniversityId);
        builder.Entity<TtsAgentRegistration>().HasQueryFilter(e => Offline || e.UniversityId == CurrentUniversityId);
        builder.Entity<AssistantConversation>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.UniversityId == CurrentUniversityId));
        builder.Entity<AssistantMessage>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.Conversation.UniversityId == CurrentUniversityId));
        builder.Entity<AssistantCitation>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.Message.Conversation.UniversityId == CurrentUniversityId));
        builder.Entity<AssistantToolInvocation>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.Message.Conversation.UniversityId == CurrentUniversityId));
        builder.Entity<KnowledgeChunk>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.UniversityId == CurrentUniversityId));
        builder.Entity<UniversityExamPolicy>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.UniversityId == CurrentUniversityId));
        builder.Entity<CurriculumSubject>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.Curriculum.Major.Department.UniversityId == CurrentUniversityId));
        builder.Entity<InvigilationRegistrationPeriod>().HasQueryFilter(period => Offline || (!SystemAdministrator && period.UniversityId == CurrentUniversityId));
        builder.Entity<InvigilationRegistrationSlot>().HasQueryFilter(slot => Offline || (!SystemAdministrator && slot.Period.UniversityId == CurrentUniversityId));
        builder.Entity<LecturerInvigilationAvailability>().HasQueryFilter(availability => Offline || (!SystemAdministrator && availability.Slot.Period.UniversityId == CurrentUniversityId));
        builder.Entity<Notification>().HasQueryFilter(notification => Offline || (SystemAdministrator ? notification.UniversityId == null : notification.UniversityId == null || notification.UniversityId == CurrentUniversityId));
        builder.Entity<UserNotification>().HasQueryFilter(receipt => Offline || (SystemAdministrator ? receipt.Notification.UniversityId == null : receipt.Notification.UniversityId == null || receipt.Notification.UniversityId == CurrentUniversityId));
        builder.Entity<University>().HasQueryFilter(e => Unrestricted || e.UniversityId == CurrentUniversityId);
        builder.Entity<UserShortcut>().HasQueryFilter(shortcut => Offline || shortcut.UserId == ShortcutOwnerId);
        builder.Entity<AppUser>().HasQueryFilter(e => Offline || (SystemAdministrator ? e.Role == UserRole.Staff : e.UniversityId == CurrentUniversityId && e.Role != UserRole.Admin));
        builder.Entity<Department>().HasQueryFilter(e => Offline || e.UniversityId == CurrentUniversityId);
        builder.Entity<Subject>().HasQueryFilter(e => Offline || e.UniversityId == CurrentUniversityId);
        builder.Entity<Semester>().HasQueryFilter(e => Offline || e.UniversityId == CurrentUniversityId);
        builder.Entity<Major>().HasQueryFilter(e => Offline || e.Department.UniversityId == CurrentUniversityId);
        builder.Entity<Curriculum>().HasQueryFilter(e => Offline || e.Major.Department.UniversityId == CurrentUniversityId);
        builder.Entity<Topic>().HasQueryFilter(e => Offline || e.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<Question>().HasQueryFilter(e => Offline || (e.Topic.Subject.UniversityId == CurrentUniversityId && (!RestrictSourceQuestions || (SourceQuestionOwner != null && (e.CreatedBy == SourceQuestionOwner || (e.Purpose == QuestionPurpose.Practice && e.Status == QuestionStatus.Active))))));
        builder.Entity<QuestionOption>().HasQueryFilter(e => Offline || (e.Question.Topic.Subject.UniversityId == CurrentUniversityId && (!RestrictSourceQuestions || (SourceQuestionOwner != null && (e.Question.CreatedBy == SourceQuestionOwner || (e.Question.Purpose == QuestionPurpose.Practice && e.Question.Status == QuestionStatus.Active))))));
        builder.Entity<LearningMaterial>().HasQueryFilter(e => Offline || e.Topic.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<StudentProfile>().HasQueryFilter(e => Offline || e.AppUser.UniversityId == CurrentUniversityId);
        builder.Entity<LecturerProfile>().HasQueryFilter(e => Offline || e.AppUser.UniversityId == CurrentUniversityId);
        builder.Entity<UserPhoto>().HasQueryFilter(x => Offline || x.User.UniversityId == CurrentUniversityId);
        builder.Entity<AccountImportPhoto>().HasQueryFilter(x => Offline || x.UniversityId == CurrentUniversityId);
        builder.Entity<QuestionImage>().HasQueryFilter(image => Offline || (image.Question.Topic.Subject.UniversityId == CurrentUniversityId && (!RestrictSourceQuestions || (SourceQuestionOwner != null && (image.Question.CreatedBy == SourceQuestionOwner || (image.Question.Purpose == QuestionPurpose.Practice && image.Question.Status == QuestionStatus.Active))))));
        builder.Entity<ExamPaperScenarioAudio>().HasQueryFilter(x => Offline || x.Paper.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamPaperScenarioAudioGeneration>().HasQueryFilter(x => Offline || x.Paper.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamAttempt>().Property(x => x.ScenarioSnapshot).HasColumnName("scenario_snapshot").HasColumnType("jsonb");
        builder.Entity<PracticeSession>().Property(x => x.PreserveQuestionOrder).HasColumnName("preserve_question_order");
        builder.Entity<PracticeAttempt>().Property(x => x.PreserveQuestionOrder).HasColumnName("preserve_question_order");
        builder.Entity<PracticeSession>().Property(x => x.ScenarioSnapshot).HasColumnName("scenario_snapshot").HasColumnType("jsonb");
        builder.Entity<PracticeAttempt>().Property(x => x.ScenarioSnapshot).HasColumnName("scenario_snapshot").HasColumnType("jsonb");
        builder.Entity<QuestionAudio>().HasQueryFilter(e => Offline || (e.Question.Topic.Subject.UniversityId == CurrentUniversityId && (!RestrictSourceQuestions || (SourceQuestionOwner != null && (e.Question.CreatedBy == SourceQuestionOwner || (e.Question.Purpose == QuestionPurpose.Practice && e.Question.Status == QuestionStatus.Active))))));
        builder.Entity<QuestionOptionAudio>().HasQueryFilter(e => Offline || (e.QuestionOption.Question.Topic.Subject.UniversityId == CurrentUniversityId && (!RestrictSourceQuestions || (SourceQuestionOwner != null && (e.QuestionOption.Question.CreatedBy == SourceQuestionOwner || (e.QuestionOption.Question.Purpose == QuestionPurpose.Practice && e.QuestionOption.Question.Status == QuestionStatus.Active))))));
        builder.Entity<QuestionAudioGeneration>().HasQueryFilter(e => Offline || (e.Question.Topic.Subject.UniversityId == CurrentUniversityId && (!RestrictSourceQuestions || (SourceQuestionOwner != null && (e.Question.CreatedBy == SourceQuestionOwner || (e.Question.Purpose == QuestionPurpose.Practice && e.Question.Status == QuestionStatus.Active))))));
        builder.Entity<ExamResult>().HasQueryFilter(e => Offline || e.Attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamQuestionResult>().HasQueryFilter(e => Offline || e.Question.Attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamGradingAssignment>().HasQueryFilter(e => Offline || e.Attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamType>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.UniversityId == CurrentUniversityId));
        builder.Entity<CodingSubmission>().HasQueryFilter(job => Offline || job.UniversityId == CurrentUniversityId);
        builder.Entity<PracticeSession>().HasQueryFilter(e => Offline || e.ExamPaper.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<PracticeParticipant>().HasQueryFilter(e => Offline || e.Session.ExamPaper.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<PracticeAttempt>().HasQueryFilter(e => Offline || e.Participant.Session.ExamPaper.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<PracticeAnswer>().HasQueryFilter(e => Offline || e.Attempt.Participant.Session.ExamPaper.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamSubject>().HasQueryFilter(e => Offline || e.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamShiftPaperSelection>().HasQueryFilter(s => Offline || s.PaperVersion.UniversityId == CurrentUniversityId);
        builder.Entity<ExamAttendanceEvent>().HasQueryFilter(attendanceEvent => Offline || attendanceEvent.UniversityId == CurrentUniversityId);
        builder.Entity<ExamPaperVersion>().HasQueryFilter(v => Offline || v.UniversityId == CurrentUniversityId);
        builder.Entity<ExamPaper>().HasQueryFilter(e => Offline || e.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamQuestion>().HasQueryFilter(e => Offline || e.ExamPaper.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<AuditLog>().HasQueryFilter(e => Offline || EF.Functions.JsonContains(e.Changes, "{\"universityId\":\"" + CurrentUniversityId + "\"}"));
        builder.Entity<ExamRoom>().HasQueryFilter(e => Offline || e.UniversityId == CurrentUniversityId);
        builder.Entity<RoomSeat>().HasQueryFilter(e => Offline || e.ExamRoom.UniversityId == CurrentUniversityId);
        builder.Entity<ExamShift>().HasQueryFilter(e => Offline || e.ExamRoom.UniversityId == CurrentUniversityId);
        builder.Entity<ExamShiftImage>().HasQueryFilter(e => Offline || e.ExamShift.ExamRoom.UniversityId == CurrentUniversityId);
        builder.Entity<ExamSchedule>().HasQueryFilter(e => Offline || e.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamEnrollment>().HasQueryFilter(e => Offline || e.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<InvigilatorAssignment>().HasQueryFilter(e => Offline || e.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<StudentExamSheet>().HasQueryFilter(e => Offline || e.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ProctoringRecording>().HasQueryFilter(recording => Offline || (!SystemAdministrator && recording.UniversityId == CurrentUniversityId));
        builder.Entity<ProctoringRecordingSegment>().HasQueryFilter(segment => Offline || (!SystemAdministrator && segment.Recording.UniversityId == CurrentUniversityId));
        builder.Entity<ExamAttemptIntegrityReview>().HasQueryFilter(review => Offline || (!SystemAdministrator && review.UniversityId == CurrentUniversityId));
        builder.Entity<ExamAttemptIntegrityEvent>().HasQueryFilter(entry => Offline || (!SystemAdministrator && entry.Review.UniversityId == CurrentUniversityId));
        builder.Entity<ExamActivitySession>().HasQueryFilter(session => Offline || (!SystemAdministrator && session.UniversityId == CurrentUniversityId));
        builder.Entity<ExamActivityLog>().HasQueryFilter(activity => Offline || (!SystemAdministrator && activity.Session.UniversityId == CurrentUniversityId));
        builder.Entity<AccountImportBatch>().HasQueryFilter(batch => Offline || (!SystemAdministrator && batch.UniversityId == CurrentUniversityId));
        builder.Entity<AccountImportRow>().HasQueryFilter(row => Offline || (!SystemAdministrator && row.Batch.UniversityId == CurrentUniversityId));
        builder.Entity<ExamAttemptSignalIncident>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.Attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId));
        builder.Entity<ExamAttemptMonitoringState>().HasQueryFilter(e => Offline || (!SystemAdministrator && e.Attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId));
        builder.Entity<ExamAttempt>().HasQueryFilter(e => Offline || e.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<AttemptQuestionSnapshot>().HasQueryFilter(e => Offline || e.Attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<AttemptAnswer>().HasQueryFilter(e => Offline || e.Question.Attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamOperation>().HasQueryFilter(e => Offline || e.Attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<RefreshToken>().HasQueryFilter(e => Offline || e.AppUser!.UniversityId == CurrentUniversityId);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        return SaveChangesAsync(acceptAllChangesOnSuccess, CancellationToken.None).GetAwaiter().GetResult();
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var faceOwners = ChangedFaceOwners();
        await using var faceTransaction = faceOwners.Length > 0 && Database.IsRelational() && Database.CurrentTransaction is null
            ? await Database.BeginTransactionAsync(cancellationToken) : null;
        await using var transaction = await ValidateWriterSessionAsync(cancellationToken);
        await ValidateUniversityWritesAsync(cancellationToken);
        await InvalidateFacesAsync(faceOwners, cancellationToken);
        var count = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        if (faceTransaction is not null) await faceTransaction.CommitAsync(cancellationToken);

        return count;
    }

    private async Task<Guid> UniversityOfAsync<T>(Guid id, Expression<Func<T, Guid?>> selector, CancellationToken cancellationToken)
        where T : class
    {
        if (_writeUniversityCache.TryGetValue((typeof(T), id), out var cached))
        {
            return cached;
        }

        var key = Model.FindEntityType(typeof(T))!.FindPrimaryKey()!.Properties[0].Name;
        var university = await Set<T>().IgnoreQueryFilters().AsNoTracking().Where(e => EF.Property<Guid>(e, key) == id).Select(selector).SingleOrDefaultAsync(cancellationToken);
        if (!university.HasValue || university == Guid.Empty)
        {
            throw new UniversityAccessException("Related resource was not found in the university.");
        }

        _writeUniversityCache[(typeof(T), id)] = university.Value;
        return university.Value;
    }

    private async Task<List<Guid>> UniversitiesOfAsync(object entity, CancellationToken cancellationToken)
    {
        // Validate every branch of a relationship, even for a SuperAdmin.
        var schedulingIds = await SchedulingUniversitiesOfAsync(entity, cancellationToken);
        if (schedulingIds is not null)
        {
            return schedulingIds;
        }

        var ids = new List<Guid>();
        switch (entity)
        {
            case AssistantConversation e:
                ids.Add(e.UniversityId);
                ids.Add(await UniversityOfAsync<AppUser>(e.StudentId, x => x.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<Subject>(e.SubjectId, x => x.UniversityId, cancellationToken));
                if (e.ActiveMaterialId.HasValue)
                {
                    ids.Add(await UniversityOfAsync<LearningMaterial>(e.ActiveMaterialId.Value, x => x.UniversityId, cancellationToken));
                }
                break;
            case AssistantMessage e:
                ids.Add(ChangeTracker.Entries<AssistantConversation>().FirstOrDefault(x => x.Entity.Id == e.ConversationId)?.Entity.UniversityId
                    ?? await UniversityOfAsync<AssistantConversation>(e.ConversationId, x => x.UniversityId, cancellationToken));
                break;
            case AssistantCitation e:
                ids.Add(ChangeTracker.Entries<AssistantMessage>().FirstOrDefault(x => x.Entity.Id == e.MessageId)?.Entity.Conversation.UniversityId
                    ?? await UniversityOfAsync<AssistantMessage>(e.MessageId, x => x.Conversation.UniversityId, cancellationToken));
                break;
            case AssistantToolInvocation e:
                ids.Add(ChangeTracker.Entries<AssistantMessage>().FirstOrDefault(x => x.Entity.Id == e.MessageId)?.Entity.Conversation.UniversityId
                    ?? await UniversityOfAsync<AssistantMessage>(e.MessageId, x => x.Conversation.UniversityId, cancellationToken));
                break;
            case KnowledgeChunk e:
                ids.Add(e.UniversityId);
                ids.Add(await UniversityOfAsync<Subject>(e.SubjectId, x => x.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<LearningMaterial>(e.MaterialId, x => x.UniversityId, cancellationToken));
                if (!await LearningMaterials.IgnoreQueryFilters().AnyAsync(x => x.MaterialId == e.MaterialId && x.Topic.SubjectId == e.SubjectId, cancellationToken))
                {
                    throw new UniversityAccessException("Chunk must belong to the material subject.");
                }
                break;
            case InvigilationRegistrationPeriod e:
                ids.Add(e.UniversityId);
                ids.Add(await UniversityOfAsync<Semester>(e.SemesterId, semester => semester.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<AppUser>(e.CreatedBy, user => user.UniversityId, cancellationToken));
                break;
            case InvigilationRegistrationSlot e:
                ids.Add(await UniversityOfAsync<InvigilationRegistrationPeriod>(e.PeriodId, period => period.UniversityId, cancellationToken));
                break;
            case LecturerInvigilationAvailability e:
                ids.Add(await UniversityOfAsync<InvigilationRegistrationSlot>(e.SlotId, slot => slot.Period.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<LecturerProfile>(e.LecturerId, lecturer => lecturer.AppUser.UniversityId, cancellationToken));
                if (e.LecturerId != _universityContext!.UserId)
                {
                    throw new UniversityAccessException("Lecturers may only change their own availability.");
                }

                break;
            case UniversityExamPolicy e:
                ids.Add(e.UniversityId);
                ids.Add(await UniversityOfAsync<AppUser>(e.UpdatedBy, u => u.UniversityId, cancellationToken));
                break;
            case CurriculumSubject e:
                // Imports insert the curriculum and its mappings in one SaveChanges.
                // Validate a new parent's major before that parent is queryable in SQL.
                var newCurriculum = ChangeTracker.Entries<Curriculum>()
                    .FirstOrDefault(c => c.State == EntityState.Added && c.Entity.CurriculumId == e.CurriculumId)?.Entity;
                ids.Add(newCurriculum is null
                    ? await UniversityOfAsync<Curriculum>(e.CurriculumId, c => c.Major.Department.UniversityId, cancellationToken)
                    : await UniversityOfAsync<Major>(newCurriculum.MajorId, m => m.Department.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<Subject>(e.SubjectId, s => s.UniversityId, cancellationToken));
                break;
            case University e:
                ids.Add(e.UniversityId);
                break;
            case AppUser e:
                if (e.UniversityId.HasValue) ids.Add(e.UniversityId.Value);
                else if (e.Role != UserRole.Admin) throw new UniversityAccessException("A university is required for this account.");
                break;
            case Department e:
                ids.Add(e.UniversityId);
                break;
            case Semester e:
                ids.Add(e.UniversityId);
                break;
            case Subject e:
                ids.Add(e.UniversityId);
                if (e.DepartmentId.HasValue)
                {
                    ids.Add(await UniversityOfAsync<Department>(e.DepartmentId.Value, x => x.UniversityId, cancellationToken));
                }

                break;
            case Major e:
                ids.Add(await UniversityOfAsync<Department>(e.DepartmentId, x => x.UniversityId, cancellationToken));
                break;
            case Curriculum e:
                ids.Add(await UniversityOfAsync<Major>(e.MajorId, x => x.Department.UniversityId, cancellationToken));
                if (e.ApprovedBy.HasValue)
                {
                    ids.Add(await UniversityOfAsync<AppUser>(e.ApprovedBy.Value, x => x.UniversityId, cancellationToken));
                }

                break;
            case Topic e:
                ids.Add(await UniversityOfAsync<Subject>(e.SubjectId, x => x.UniversityId, cancellationToken));
                break;
            case ExamShiftPaperSelection e:
                ids.Add(await ShiftUniversityAsync(e.ExamShiftId, cancellationToken));
                ids.Add(await UniversityOfAsync<ExamPaperVersion>(e.PaperVersionId, v => v.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<AppUser>(e.SelectedBy, u => u.UniversityId, cancellationToken));
                break;
            case ExamShiftImage e:
                ids.Add(await ShiftUniversityAsync(e.ExamShiftId, cancellationToken));
                break;
            case ExamAttendanceEvent attendanceEvent:
                ids.Add(attendanceEvent.UniversityId);
                ids.Add(await UniversityOfAsync<ExamEnrollment>(attendanceEvent.EnrollmentId, enrollment => enrollment.ExamSchedule.ExamSubject.Subject.UniversityId, cancellationToken));
                if (attendanceEvent.ActorId.HasValue)
                {
                    ids.Add(await UniversityOfAsync<AppUser>(attendanceEvent.ActorId.Value, user => user.UniversityId, cancellationToken));
                }
                break;
            case ExamPaperVersion e:
                ids.Add(e.UniversityId);
                ids.Add(await UniversityOfAsync<ExamPaper>(e.ExamPaperId, p => p.ExamSubject.Subject.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<AppUser>(e.SealedBy, u => u.UniversityId, cancellationToken));
                break;
            case ExamType e:
                ids.Add(e.UniversityId);
                break;
            case Question e:
                ids.Add(await UniversityOfAsync<ExamType>(e.ExamTypeId, x => x.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<Topic>(e.TopicId, x => x.Subject.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<AppUser>(e.CreatedBy, x => x.UniversityId, cancellationToken));
                break;
            case QuestionOption e:
                // Batch creation persists the parent and its options in one SaveChanges.
                // The parent is not queryable from PostgreSQL yet; validate its tracked
                // topic while the Question entry separately validates its own actor/scope.
                ids.Add(_pendingQuestionTopics.TryGetValue(e.QuestionId, out var newTopicId) ? await UniversityOfAsync<Topic>(newTopicId, x => x.Subject.UniversityId, cancellationToken) : await UniversityOfAsync<Question>(e.QuestionId, x => x.Topic.Subject.UniversityId, cancellationToken));
                break;
            case FaceSignInConsent consent:
                ids.Add(consent.UniversityId);
                ids.Add(await UniversityOfAsync<AppUser>(consent.UserId, x => x.UniversityId, cancellationToken));
                break;
            case UserPhoto photo:
                ids.Add(await UniversityOfAsync<AppUser>(photo.UserId, x => x.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<AccountImportPhoto>(photo.UploadId, x => x.UniversityId, cancellationToken));
                break;
            case AccountImportPhoto photo:
                ids.Add(photo.UniversityId);
                break;
            case QuestionImage image:
                ids.Add(_pendingQuestionTopics.TryGetValue(image.QuestionId, out var imageTopicId)
                    ? await UniversityOfAsync<Topic>(imageTopicId, x => x.Subject.UniversityId, cancellationToken)
                    : await UniversityOfAsync<Question>(image.QuestionId, question => question.Topic.Subject.UniversityId, cancellationToken));
                break;
            case ExamPaperScenarioAudio e:
                return await UniversitiesOfAsync(await ExamPapers.Include(p => p.ExamSubject).ThenInclude(s => s.Subject).SingleAsync(p => p.ExamPaperId == e.ExamPaperId, cancellationToken), cancellationToken);
            case ExamPaperScenarioAudioGeneration e:
                var pendingPaper = ChangeTracker.Entries<ExamPaper>().FirstOrDefault(p => p.Entity.ExamPaperId == e.ExamPaperId)?.Entity;
                if (pendingPaper is not null)
                {
                    return await UniversitiesOfAsync(pendingPaper, cancellationToken);
                }
                return await UniversitiesOfAsync(await ExamPapers.Include(p => p.ExamSubject).ThenInclude(s => s.Subject).SingleAsync(p => p.ExamPaperId == e.ExamPaperId, cancellationToken), cancellationToken);
            case QuestionAudio e:
                ids.Add(await UniversityOfAsync<Question>(e.QuestionId, x => x.Topic.Subject.UniversityId, cancellationToken));
                break;
            case QuestionOptionAudio e:
                ids.Add(await UniversityOfAsync<QuestionOption>(e.OptionId, x => x.Question.Topic.Subject.UniversityId, cancellationToken));
                break;
            case QuestionAudioGeneration e:
                // Rows are queued in the same SaveChanges that creates a question or option.
                // Option rows always carry their question, so resolve scope through the question.
                ids.Add(_pendingQuestionTopics.TryGetValue(e.QuestionId, out var generationTopicId) ? await UniversityOfAsync<Topic>(generationTopicId, x => x.Subject.UniversityId, cancellationToken) : await UniversityOfAsync<Question>(e.QuestionId, x => x.Topic.Subject.UniversityId, cancellationToken));
                break;
            case LearningMaterial e:
                var materialUniversity = await UniversityOfAsync<Topic>(e.TopicId, x => x.Subject.UniversityId, cancellationToken);
                // Older offline fixtures can omit the denormalized university; HTTP writes cannot.
                ids.Add(materialUniversity);
                ids.Add(e.UniversityId);
                var systemUploader = await AppUsers.IgnoreQueryFilters().AsNoTracking().AnyAsync(u => u.UserId == e.UploadedBy && u.Role == UserRole.Admin, cancellationToken);
                if (!systemUploader)
                {
                    ids.Add(await UniversityOfAsync<AppUser>(e.UploadedBy, x => x.UniversityId, cancellationToken));
                }

                break;
            case CodingJobDispatch dispatch:
                var pendingSubmission = ChangeTracker.Entries<CodingSubmission>()
                    .FirstOrDefault(e => e.Entity.SubmissionId == dispatch.SubmissionId)?.Entity;
                ids.Add(pendingSubmission?.UniversityId ?? await UniversityOfAsync<CodingSubmission>(dispatch.SubmissionId, s => s.UniversityId, cancellationToken));
                break;
            case CodingSubmission job:
                ids.Add(job.UniversityId);
                ids.Add(await UniversityOfAsync<AppUser>(job.StudentId, x => x.UniversityId, cancellationToken));
                if (job.ExamAttemptId is { } examAttemptId)
                {
                    ids.Add(await UniversityOfAsync<ExamAttempt>(examAttemptId,
                        x => x.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId, cancellationToken));
                }

                if (job.PracticeAttemptId is { } practiceAttemptId)
                {
                    ids.Add(await UniversityOfAsync<PracticeAttempt>(practiceAttemptId,
                        x => x.Participant.Session.ExamPaper.ExamSubject.Subject.UniversityId, cancellationToken));
                }
                break;
            case PracticeSession e:
                ids.Add(await UniversityOfAsync<ExamPaper>(e.ExamPaperId, x => x.ExamSubject.Subject.UniversityId, cancellationToken));
                break;
            case PracticeParticipant e:
                ids.Add(await UniversityOfAsync<PracticeSession>(e.PracticeSessionId, x => x.ExamPaper.ExamSubject.Subject.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<AppUser>(e.StudentId, x => x.UniversityId, cancellationToken));
                break;
            case PracticeAttempt e:
                ids.Add(await UniversityOfAsync<PracticeParticipant>(e.PracticeParticipantId, x => x.Session.ExamPaper.ExamSubject.Subject.UniversityId, cancellationToken));
                break;
            case PracticeAnswer e:
                ids.Add(await UniversityOfAsync<PracticeAttempt>(e.PracticeAttemptId, x => x.Participant.Session.ExamPaper.ExamSubject.Subject.UniversityId, cancellationToken));
                if (e.GradedBy.HasValue) ids.Add(await UniversityOfAsync<AppUser>(e.GradedBy.Value, x => x.UniversityId, cancellationToken));
                break;
            case ExamSubject e:
                ids.Add(await UniversityOfAsync<ExamType>(e.ExamTypeId, x => x.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<Subject>(e.SubjectId, x => x.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<Semester>(e.SemesterId, x => x.UniversityId, cancellationToken));
                if (!await AppUsers.IgnoreQueryFilters().AnyAsync(u => u.UserId == e.CreatedBy && u.Role == UserRole.Admin, cancellationToken))
                {
                    ids.Add(await UniversityOfAsync<AppUser>(e.CreatedBy, x => x.UniversityId, cancellationToken));
                }

                break;
            case ExamPaper e:
                ids.Add(await UniversityOfAsync<ExamSubject>(e.ExamSubjectId, x => x.Subject.UniversityId, cancellationToken));
                break;
            case ExamQuestion e:
                var parent = ChangeTracker.Entries<ExamPaper>().FirstOrDefault(p => p.Entity.ExamPaperId == e.ExamPaperId)?.Entity;
                var examSubjectId = parent?.ExamSubjectId ?? await ExamPapers.IgnoreQueryFilters().Where(p => p.ExamPaperId == e.ExamPaperId).Select(p => p.ExamSubjectId).SingleAsync(cancellationToken);
                ids.Add(await UniversityOfAsync<ExamSubject>(examSubjectId, x => x.Subject.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<Question>(e.QuestionId, x => x.Topic.Subject.UniversityId, cancellationToken));
                var expectedSubject = await ExamSubjects.IgnoreQueryFilters().Where(x => x.ExamSubjectId == examSubjectId).Select(x => x.SubjectId).SingleAsync(cancellationToken);
                if (!await Questions.IgnoreQueryFilters().AnyAsync(q => q.QuestionId == e.QuestionId && q.Topic.SubjectId == expectedSubject, cancellationToken))
                {
                    throw new UniversityAccessException("Question must belong to the exam subject.");
                }

                break;
            case AuditLog e:
                using (var json = System.Text.Json.JsonDocument.Parse(e.Changes))
                    ids.Add(json.RootElement.GetProperty("universityId").GetGuid());
                break;
            case StudentProfile e:
                ids.Add(await UniversityOfAsync<AppUser>(e.UserId, x => x.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<Major>(e.MajorId, x => x.Department.UniversityId, cancellationToken));
                ids.Add(await UniversityOfAsync<Curriculum>(e.CurriculumId, x => x.Major.Department.UniversityId, cancellationToken));
                break;
            case LecturerProfile e:
                ids.Add(await UniversityOfAsync<AppUser>(e.UserId, x => x.UniversityId, cancellationToken));
                if (e.DepartmentId.HasValue)
                {
                    ids.Add(await UniversityOfAsync<Department>(e.DepartmentId.Value, x => x.UniversityId, cancellationToken));
                }

                break;
        }

        return ids;
    }

    private async Task ValidateUniversityWritesAsync(CancellationToken cancellationToken)
    {
        // Offline migrations/fixtures explicitly omit the request context.
        if (_universityContext is null)
        {
            return;
        }

        // Resolution is cached only within this validation pass; never reuse scope
        // decisions across SaveChanges calls or repeatedly detect a large import graph.
        _writeUniversityCache.Clear();
        _pendingQuestionTopics.Clear();
        _releaseScheduleByAttempt.Clear();
        _releasedScheduleCache.Clear();
        ChangeTracker.DetectChanges();
        var changes = ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList();
        _invigilationWriter = null;
        PreparePendingSchedulingParents();
        await PrepareNotificationValidationAsync(changes, cancellationToken);
        await ValidateGestureWritesAsync(changes, cancellationToken);
        foreach (var question in changes.Where(e => e.State == EntityState.Added).Select(e => e.Entity).OfType<Question>())
        {
            _pendingQuestionTopics.Add(question.QuestionId, question.TopicId);
        }

        var questionOwners = changes.Where(x => x.State == EntityState.Added).Select(x => x.Entity).OfType<Question>()
            .ToDictionary(x => x.QuestionId, x => (Owner: x.CreatedBy, Purpose: x.Purpose));
        foreach (var entry in changes)
        {
            if (entry.Entity is FaceEmbedding or FaceSignInTicket or FaceSignInAttempt)
                throw new UniversityAccessException("Biometric data can only be written by the face sign-in workflow.");
            if (entry.Entity is FaceSignInConsent consent &&
                (_universityContext.Role != "Student" || consent.UserId != _universityContext.UserId || consent.UniversityId != CurrentUniversityId))
                throw new UniversityAccessException("Only students can manage their own face sign-in consent.");
            await ValidateQuestionOwnerForWriteAsync(entry, questionOwners, cancellationToken);
            if (entry.Entity is CredentialEmail email)
            {
                var addedUser = changes.Where(x => x.State == EntityState.Added).Select(x => x.Entity).OfType<AppUser>().SingleOrDefault(x => x.UserId == email.UserId);
                if (entry.State != EntityState.Added || addedUser is null || email.Kind != "AccountCreated" || email.Status != "Pending" ||
                    addedUser.Email != email.Recipient || addedUser.SecurityVersion != email.SecurityVersion)
                { throw new UniversityAccessException("Credential email must accompany account creation."); }
                continue;
            }
            if (entry.Entity is UniversityContactRequest)
            {
                await ValidateUniversityContactWriteAsync(entry, cancellationToken);
                continue;
            }
            if (entry.Entity is AuditLog { EntityType: "UniversityContactRequest" } contactAudit)
            {
                if (!SystemAdministrator || entry.State != EntityState.Added || contactAudit.ActorId != _universityContext.UserId)
                {
                    throw new UniversityAccessException("Only an administrator can append contact request audit records.");
                }
                continue;
            }
            if (entry.Entity is GestureSetting or GestureBinding || entry.Entity is AuditLog { EntityType: "GestureConfiguration" })
            {
                continue;
            }

            if (entry.Entity is DesktopRelease release)
            {
                if (!_universityContext.IsSystemAdministrator || _universityContext.UserId is not Guid adminId ||
                    entry.State == EntityState.Deleted || release.CreatedBy == Guid.Empty)
                    throw new UniversityAccessException("Only a system administrator can manage desktop releases.");
                if (entry.State == EntityState.Added && release.CreatedBy != adminId)
                    throw new UniversityAccessException("Desktop release creator must be the administrator.");
                if (entry.State == EntityState.Modified)
                {
                    var original = await entry.GetDatabaseValuesAsync(cancellationToken);
                    if (original is null || entry.Properties.Any(property =>
                        property.Metadata.Name is not (nameof(DesktopRelease.IsPublished) or nameof(DesktopRelease.PublishedAt)) &&
                        !Equals(property.CurrentValue, original[property.Metadata.Name])))
                        throw new UniversityAccessException("Only desktop release publication may be changed.");
                }
                continue;
            }

            if (entry.Entity is UserShortcut)
            {
                await ValidateUserShortcutWriteAsync(entry, cancellationToken);
                continue;
            }

            if (entry.Entity is Notification or UserNotification)
            {
                await ValidateNotificationWriteAsync(entry, cancellationToken);
                continue;
            }

            if (entry.Entity is InvigilationRegistrationPeriod or InvigilationRegistrationSlot or LecturerInvigilationAvailability)
            {
                await ValidateInvigilationWriterAsync(entry, cancellationToken);
            }

            // Authentication and account security repositories manage bearer refresh tokens.
            if (entry.Entity is RefreshToken)
            {
                continue;
            }

            if (!Unrestricted && !CurrentUniversityId.HasValue)
            {
                throw new UniversityAccessException("A university is required.");
            }

            if (entry.Entity is AuditLog && entry.State != EntityState.Added)
            {
                throw new UniversityAccessException("Audit records are append-only.");
            }

            if (entry.Entity is ExamType && _universityContext.Role != "Staff")
            {
                throw new UniversityAccessException("Only Staff can manage their university exam types.");
            }

            if (_universityContext.IsSystemAdministrator && entry.Entity is not (University or AppUser))
            {
                throw new UniversityAccessException("System administrators cannot modify university business data.");
            }

            if (entry.Entity is University && !_universityContext.IsSystemAdministrator)
            {
                var allowed = new[]
                {
                    nameof(University.Name),
                    nameof(University.ShortName),
                    nameof(University.NameEn),
                    nameof(University.Address),
                    nameof(University.Phone),
                    nameof(University.ContactEmail),
                    nameof(University.LogoUrl),
                    nameof(University.UpdatedAt)
                };
                var storedUniversity = entry.State == EntityState.Modified ? await entry.GetDatabaseValuesAsync(cancellationToken) : null;
                if (storedUniversity is null || entry.Properties.Any(p => !allowed.Contains(p.Metadata.Name) && !Equals(p.CurrentValue, storedUniversity[p.Metadata.Name])))
                {
                    throw new UniversityAccessException("Only a system administrator can change university identity or status.");
                }
            }

            if (entry.Entity is AppUser user)
            {
                if (!_universityContext.IsSystemAdministrator && user.Role is UserRole.Admin or UserRole.Staff)
                {
                    throw new UniversityAccessException("Only a system administrator can manage Staff or Admin accounts.");
                }

                if (_universityContext.IsSystemAdministrator && user.Role != UserRole.Staff)
                {
                    throw new UniversityAccessException("System administrators manage Staff accounts through this API.");
                }
            }

            Guid? originalUniversity = null;
            if (entry.State != EntityState.Added)
            {
                var original = await entry.GetDatabaseValuesAsync(cancellationToken);
                if (original is null)
                {
                    throw new UniversityAccessException("Resource not found.");
                }

                if (entry.Entity is AppUser && !_universityContext.IsSystemAdministrator && ((UserRole)original[nameof(AppUser.Role)]!is UserRole.Admin or UserRole.Staff))
                {
                    throw new UniversityAccessException("Only a system administrator can manage privileged accounts.");
                }

                var originalIds = await UniversitiesOfAsync(original.ToObject(), cancellationToken);
                if (originalIds.Count > 0)
                {
                    originalUniversity = originalIds[0];
                }

                if (!Unrestricted && originalIds.Any(id => id != CurrentUniversityId))
                {
                    throw new UniversityAccessException("Resource not found in the university.");
                }
            }

            if (entry.State == EntityState.Added && !Unrestricted && entry.Metadata.FindProperty("UniversityId")is not null)
            {
                var supplied = (Guid)entry.Property("UniversityId").CurrentValue!;
                if (supplied != Guid.Empty && supplied != CurrentUniversityId)
                {
                    throw new UniversityAccessException("University does not match the current account.");
                }

                entry.Property("UniversityId").CurrentValue = CurrentUniversityId!.Value;
            }

            var ids = await UniversitiesOfAsync(entry.Entity, cancellationToken);
            // Reparenting an existing resource can also move all its descendants.
            // Even SuperAdmin must not move a resource to a different university.
            if (originalUniversity.HasValue && ids.Any(id => id != originalUniversity.Value))
            {
                throw new UniversityAccessException("An existing resource cannot change university.");
            }

            if (ids.Any(id => id == Guid.Empty) || ids.Distinct().Count() > 1 || (!Unrestricted && ids.Any(id => id != CurrentUniversityId)))
            {
                throw new UniversityAccessException("All related resources must belong to the same university.");
            }

            if (await IsReleasedResourceAsync(entry.Entity, cancellationToken))
            {
                throw new UniversityAccessException("Released results and their exam resources are immutable.");
            }
        }
    }
}
