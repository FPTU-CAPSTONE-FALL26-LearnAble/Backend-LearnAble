using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class StudentPhotoRepository(LearnAbleDbContext db) : GenericRepository<StudentPhoto>(db), IStudentPhotoRepository
{
    public Task<AccountImportPhoto?> UploadAsync(Guid id, CancellationToken ct) => Context.Set<AccountImportPhoto>().SingleOrDefaultAsync(x => x.PhotoId == id, ct);
    public Task<StudentProfile?> StudentAsync(Guid id, CancellationToken ct) => Context.StudentProfiles.Include(x => x.AppUser)
        .Include(x => x.Photo).ThenInclude(x => x!.Upload).SingleOrDefaultAsync(x => x.UserId == id, ct);
    public Task<bool> CanReadForExamAsync(Guid studentId, Guid actorId, string role, CancellationToken ct) => Context.ExamEnrollments.AnyAsync(e =>
        e.StudentId == studentId && e.Status == ExamEnrollmentStatus.Registered &&
        (role == "Lecturer" && Context.InvigilatorAssignments.Any(a => a.ExamScheduleId == e.ExamScheduleId && a.LecturerId == actorId && a.Status == InvigilatorAssignmentStatus.Assigned) ||
         role == "Examiner"), ct);
    public Task<IRepositoryTransaction?> BeginAsync(CancellationToken ct) => new ExamRoomOperationRepository(Context).BeginOperationAsync(ct);
    public void AddUpload(AccountImportPhoto upload) => Context.Add(upload);
    public void AddPhoto(StudentPhoto photo) => Context.Add(photo);
    public void RemovePhoto(StudentPhoto photo) => Context.Remove(photo);
    public void Audit(Guid actor, Guid university, Guid student, string action) => Context.AuditLogs.Add(new AuditLog
    { ActorId = actor, EntityId = student, EntityType = "StudentPhoto", Action = action, OccurredAt = DateTimeOffset.UtcNow,
        Changes = System.Text.Json.JsonSerializer.Serialize(new { universityId = university }) });
    public async Task SaveAsync(CancellationToken ct) => await SaveChangesAsync(ct);
    public void Clear() => Context.ChangeTracker.Clear();
}
