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
    private bool Unrestricted => _universityContext is null || _universityContext.IsSuperAdmin;
    private Guid? CurrentUniversityId => _universityContext?.UniversityId;

    private void ConfigureUniversityFilters(ModelBuilder builder)
    {
        builder.Entity<University>().HasQueryFilter(e => Unrestricted || e.UniversityId == CurrentUniversityId);
        builder.Entity<AppUser>().HasQueryFilter(e => Unrestricted || e.UniversityId == CurrentUniversityId);
        builder.Entity<Department>().HasQueryFilter(e => Unrestricted || e.UniversityId == CurrentUniversityId);
        builder.Entity<Subject>().HasQueryFilter(e => Unrestricted || e.UniversityId == CurrentUniversityId);
        builder.Entity<Semester>().HasQueryFilter(e => Unrestricted || e.UniversityId == CurrentUniversityId);
        builder.Entity<Major>().HasQueryFilter(e => Unrestricted || e.Department.UniversityId == CurrentUniversityId);
        builder.Entity<Curriculum>().HasQueryFilter(e => Unrestricted || e.Major.Department.UniversityId == CurrentUniversityId);
        builder.Entity<Topic>().HasQueryFilter(e => Unrestricted || e.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<Question>().HasQueryFilter(e => Unrestricted || e.Topic.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<QuestionOption>().HasQueryFilter(e => Unrestricted || e.Question.Topic.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<LearningMaterial>().HasQueryFilter(e => Unrestricted || e.Topic.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<StudentProfile>().HasQueryFilter(e => Unrestricted || e.AppUser.UniversityId == CurrentUniversityId);
        builder.Entity<LecturerProfile>().HasQueryFilter(e => Unrestricted || e.AppUser.UniversityId == CurrentUniversityId);
        builder.Entity<QuestionAudio>().HasQueryFilter(e => Unrestricted || e.Question.Topic.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<QuestionOptionAudio>().HasQueryFilter(e => Unrestricted || e.QuestionOption.Question.Topic.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamType>().HasQueryFilter(e => true);
        builder.Entity<ExamSubject>().HasQueryFilter(e => Unrestricted || e.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamPaper>().HasQueryFilter(e => Unrestricted || e.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamQuestion>().HasQueryFilter(e => Unrestricted || e.ExamPaper.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<AuditLog>().HasQueryFilter(e => Unrestricted || EF.Functions.JsonContains(e.Changes, "{\"universityId\":\"" + CurrentUniversityId + "\"}"));
        builder.Entity<ExamRoom>().HasQueryFilter(e => Unrestricted || e.UniversityId == CurrentUniversityId);
        builder.Entity<RoomSeat>().HasQueryFilter(e => Unrestricted || e.ExamRoom.UniversityId == CurrentUniversityId);
        builder.Entity<ExamShift>().HasQueryFilter(e => Unrestricted || e.ExamRoom.UniversityId == CurrentUniversityId);
        builder.Entity<ExamSchedule>().HasQueryFilter(e => Unrestricted || e.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamEnrollment>().HasQueryFilter(e => Unrestricted || e.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<InvigilatorAssignment>().HasQueryFilter(e => Unrestricted || e.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<StudentExamSheet>().HasQueryFilter(e => Unrestricted || e.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamAttempt>().HasQueryFilter(e => Unrestricted || e.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<AttemptQuestionSnapshot>().HasQueryFilter(e => Unrestricted || e.Attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<AttemptAnswer>().HasQueryFilter(e => Unrestricted || e.Question.Attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<ExamOperation>().HasQueryFilter(e => Unrestricted || e.Attempt.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == CurrentUniversityId);
        builder.Entity<RefreshToken>().HasQueryFilter(e => Unrestricted || e.AppUser!.UniversityId == CurrentUniversityId);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidateUniversityWritesAsync(CancellationToken.None).GetAwaiter().GetResult();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        await ValidateUniversityWritesAsync(cancellationToken);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private async Task<Guid> UniversityOfAsync<T>(Guid id, Expression<Func<T, Guid>> selector, CancellationToken ct)
        where T : class
    {
        var key = Model.FindEntityType(typeof(T))!.FindPrimaryKey()!.Properties[0].Name;
        var university = await Set<T>().IgnoreQueryFilters().AsNoTracking().Where(e => EF.Property<Guid>(e, key) == id).Select(selector).Cast<Guid?>().SingleOrDefaultAsync(ct);
        if (!university.HasValue || university == Guid.Empty)
        {
            throw new UniversityAccessException("Related resource was not found in the university.");
        }

        return university.Value;
    }

    private async Task<List<Guid>> UniversitiesOfAsync(object entity, CancellationToken ct)
    {
        // Validate every branch of a relationship, even for a SuperAdmin.
        var schedulingIds = await SchedulingUniversitiesOfAsync(entity, ct);
        if (schedulingIds is not null)
        {
            return schedulingIds;
        }

        var ids = new List<Guid>();
        switch (entity)
        {
            case University e:
                ids.Add(e.UniversityId);
                break;
            case AppUser e:
                ids.Add(e.UniversityId);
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
                    ids.Add(await UniversityOfAsync<Department>(e.DepartmentId.Value, x => x.UniversityId, ct));
                }

                break;
            case Major e:
                ids.Add(await UniversityOfAsync<Department>(e.DepartmentId, x => x.UniversityId, ct));
                break;
            case Curriculum e:
                ids.Add(await UniversityOfAsync<Major>(e.MajorId, x => x.Department.UniversityId, ct));
                if (e.ApprovedBy.HasValue)
                {
                    ids.Add(await UniversityOfAsync<AppUser>(e.ApprovedBy.Value, x => x.UniversityId, ct));
                }

                break;
            case Topic e:
                ids.Add(await UniversityOfAsync<Subject>(e.SubjectId, x => x.UniversityId, ct));
                break;
            case Question e:
                ids.Add(await UniversityOfAsync<Topic>(e.TopicId, x => x.Subject.UniversityId, ct));
                ids.Add(await UniversityOfAsync<AppUser>(e.CreatedBy, x => x.UniversityId, ct));
                break;
            case QuestionOption e:
                ids.Add(await UniversityOfAsync<Question>(e.QuestionId, x => x.Topic.Subject.UniversityId, ct));
                break;
            case QuestionAudio e:
                ids.Add(await UniversityOfAsync<Question>(e.QuestionId, x => x.Topic.Subject.UniversityId, ct));
                break;
            case QuestionOptionAudio e:
                ids.Add(await UniversityOfAsync<QuestionOption>(e.OptionId, x => x.Question.Topic.Subject.UniversityId, ct));
                break;
            case LearningMaterial e:
                var materialUniversity = await UniversityOfAsync<Topic>(e.TopicId, x => x.Subject.UniversityId, ct);
                // Older offline fixtures can omit the denormalized university; HTTP writes cannot.
                ids.Add(materialUniversity);
                ids.Add(e.UniversityId);
                var systemUploader = await AppUsers.IgnoreQueryFilters().AsNoTracking().AnyAsync(u => u.UserId == e.UploadedBy && u.IsSuperAdmin && u.Role == UserRole.Admin, ct);
                if (!systemUploader)
                {
                    ids.Add(await UniversityOfAsync<AppUser>(e.UploadedBy, x => x.UniversityId, ct));
                }

                break;
            case ExamSubject e:
                ids.Add(await UniversityOfAsync<Subject>(e.SubjectId, x => x.UniversityId, ct));
                ids.Add(await UniversityOfAsync<Semester>(e.SemesterId, x => x.UniversityId, ct));
                if (!await AppUsers.IgnoreQueryFilters().AnyAsync(u => u.UserId == e.CreatedBy && u.IsSuperAdmin && u.Role == UserRole.Admin, ct))
                {
                    ids.Add(await UniversityOfAsync<AppUser>(e.CreatedBy, x => x.UniversityId, ct));
                }

                break;
            case ExamPaper e:
                ids.Add(await UniversityOfAsync<ExamSubject>(e.ExamSubjectId, x => x.Subject.UniversityId, ct));
                break;
            case ExamQuestion e:
                var parent = ChangeTracker.Entries<ExamPaper>().FirstOrDefault(p => p.Entity.ExamPaperId == e.ExamPaperId)?.Entity;
                var examSubjectId = parent?.ExamSubjectId ?? await ExamPapers.IgnoreQueryFilters().Where(p => p.ExamPaperId == e.ExamPaperId).Select(p => p.ExamSubjectId).SingleAsync(ct);
                ids.Add(await UniversityOfAsync<ExamSubject>(examSubjectId, x => x.Subject.UniversityId, ct));
                ids.Add(await UniversityOfAsync<Question>(e.QuestionId, x => x.Topic.Subject.UniversityId, ct));
                var expectedSubject = await ExamSubjects.IgnoreQueryFilters().Where(x => x.ExamSubjectId == examSubjectId).Select(x => x.SubjectId).SingleAsync(ct);
                if (!await Questions.IgnoreQueryFilters().AnyAsync(q => q.QuestionId == e.QuestionId && q.Topic.SubjectId == expectedSubject, ct))
                {
                    throw new UniversityAccessException("Question must belong to the exam subject.");
                }

                break;
            case AuditLog e:
                using (var json = System.Text.Json.JsonDocument.Parse(e.Changes))
                    ids.Add(json.RootElement.GetProperty("universityId").GetGuid());
                break;
            case StudentProfile e:
                ids.Add(await UniversityOfAsync<AppUser>(e.UserId, x => x.UniversityId, ct));
                ids.Add(await UniversityOfAsync<Major>(e.MajorId, x => x.Department.UniversityId, ct));
                ids.Add(await UniversityOfAsync<Curriculum>(e.CurriculumId, x => x.Major.Department.UniversityId, ct));
                break;
            case LecturerProfile e:
                ids.Add(await UniversityOfAsync<AppUser>(e.UserId, x => x.UniversityId, ct));
                if (e.DepartmentId.HasValue)
                {
                    ids.Add(await UniversityOfAsync<Department>(e.DepartmentId.Value, x => x.UniversityId, ct));
                }

                break;
        }

        return ids;
    }

    private async Task ValidateUniversityWritesAsync(CancellationToken ct)
    {
        // Offline migrations/fixtures explicitly omit the request context.
        if (_universityContext is null)
        {
            return;
        }

        ChangeTracker.DetectChanges();
        var changes = ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList();
        foreach (var entry in changes)
        {
            // AuthenticationRepository is the only HTTP write path for bearer refresh tokens.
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

            if (entry.Entity is ExamType && !_universityContext.IsSuperAdmin)
            {
                throw new UniversityAccessException("Only a system administrator can manage exam types.");
            }

            if (entry.Entity is University && !_universityContext.IsSuperAdmin)
            {
                throw new UniversityAccessException("Only a system administrator can manage universities.");
            }

            if (entry.Entity is AppUser user)
            {
                if (user.IsSuperAdmin && user.Role != UserRole.Admin)
                {
                    throw new UniversityAccessException("System administration requires the Admin role.");
                }

                if (user.IsSuperAdmin && !_universityContext.IsSuperAdmin)
                {
                    throw new UniversityAccessException("Only a system administrator can manage privileged accounts.");
                }
            }

            Guid? originalUniversity = null;
            if (entry.State != EntityState.Added)
            {
                var original = await entry.GetDatabaseValuesAsync(ct);
                if (original is null)
                {
                    throw new UniversityAccessException("Resource not found.");
                }

                if (entry.Entity is AppUser && !_universityContext.IsSuperAdmin && (bool)original[nameof(AppUser.IsSuperAdmin)]!)
                {
                    throw new UniversityAccessException("Only a system administrator can manage privileged accounts.");
                }

                var originalIds = await UniversitiesOfAsync(original.ToObject(), ct);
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

            var ids = await UniversitiesOfAsync(entry.Entity, ct);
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
        }
    }
}
