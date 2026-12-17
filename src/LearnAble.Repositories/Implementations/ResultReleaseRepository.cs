using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class ResultReleaseRepository(LearnAbleDbContext db) : IResultReleaseRepository
{
    public async Task StageOfficialAsync(ExamSchedule schedule, CancellationToken ct)
    {
        var students = await db.ExamEnrollments.Where(e => e.ExamScheduleId == schedule.ExamScheduleId && e.Status == ExamEnrollmentStatus.Registered)
            .Select(e => e.StudentId).Distinct().ToListAsync(ct);
        await StageAsync(new ResultReleaseEvent
        {
            SourceType = "Official", SourceId = schedule.ExamScheduleId, ReleaseRevision = schedule.ResultsRevision,
            UniversityId = schedule.ExamSubject.Subject.UniversityId, ReleasedBy = schedule.ResultsReleasedBy!.Value,
            ReleasedAt = schedule.ResultsReleasedAt!.Value, Name = schedule.ExamSubject.Name
        }, students, ct);
    }
    public Task StagePracticeAsync(PracticeSession session, Guid actorId, CancellationToken ct) => StageAsync(new ResultReleaseEvent
    {
        SourceType = "Practice", SourceId = session.PracticeSessionId, ReleaseRevision = session.Revision,
        UniversityId = session.ExamPaper.ExamSubject.Subject.UniversityId, ReleasedBy = actorId,
        ReleasedAt = session.ReleasedAt!.Value, Name = session.Name
    }, session.Participants.Where(p => p.Attempts.Any(a => a.SubmittedAt != null)).Select(p => p.StudentId).Distinct().ToList(), ct);

    private async Task StageAsync(ResultReleaseEvent release, List<Guid> students, CancellationToken ct)
    {
        if (await db.Set<ResultReleaseEvent>().AnyAsync(e => e.SourceType == release.SourceType && e.SourceId == release.SourceId && e.ReleaseRevision == release.ReleaseRevision, ct)) return;
        db.Add(release);
        foreach (var student in students)
        foreach (var channel in new[] { "Email", "Notification" })
            db.Add(new ResultReleaseDelivery { Event = release, EventId = release.EventId, StudentId = student, Channel = channel, AvailableAt = release.ReleasedAt });
        // The caller saves through the result-release transaction.
    }
}

public sealed class ResultReleaseWorkerRepository(DbContextOptions<LearnAbleDbContext> options) : IResultReleaseWorkerRepository, IAsyncDisposable
{
    private readonly LearnAbleDbContext _db = new(options);
    public Task<List<ResultReleaseDelivery>> DueAsync(string channel, DateTimeOffset now, bool includeFailed, CancellationToken ct) => _db.Set<ResultReleaseDelivery>().AsNoTracking()
        .Where(d => d.Channel == channel && d.AvailableAt <= now && (d.Status == "Pending" || d.Status == "Processing" && d.LeaseUntil <= now || includeFailed && d.Status == "Failed") &&
            (d.PublishedAt == null || d.Status != "Failed" && d.PublishedAt < now.AddMinutes(-3)))
        .OrderBy(d => d.AvailableAt).Take(50).ToListAsync(ct);
    public async Task MarkPublishedAsync(Guid id, int attempt, DateTimeOffset now, CancellationToken ct)
    {
        await _db.Set<ResultReleaseDelivery>().Where(d => d.DeliveryId == id && d.Attempts == attempt)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.PublishedAt, now), ct);
    }
    public async Task<ResultReleaseDelivery?> ClaimAsync(Guid id, int attempt, DateTimeOffset now, CancellationToken ct)
    {
        await using var transaction = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync(ct) : null;
        if (_db.Database.IsNpgsql()) await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM result_release_delivery WHERE \"DeliveryId\"={id} FOR UPDATE", ct);
        var delivery = await _db.Set<ResultReleaseDelivery>().Include(d => d.Event).SingleOrDefaultAsync(d => d.DeliveryId == id, ct);
        if (delivery is null || delivery.Attempts != attempt || delivery.AvailableAt > now ||
            !(delivery.Status == "Pending" || delivery.Status == "Processing" && delivery.LeaseUntil <= now)) return null;
        if (delivery.Attempts >= 5)
        {
            delivery.Attempts++;
            delivery.Status = "Failed"; delivery.FailureCode = "DELIVERY_RETRIES_EXHAUSTED";
            delivery.PublishedAt = null; delivery.CompletedAt = now; delivery.LeaseUntil = null;
            await _db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return null;
        }
        delivery.Attempts++; delivery.Status = "Processing"; delivery.LeaseId = Guid.NewGuid(); delivery.LeaseUntil = now.AddMinutes(2);
        await _db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return delivery;
    }
    public async Task<AppUser?> RecipientAsync(ResultReleaseDelivery d, CancellationToken ct)
    {
        var user = await _db.AppUsers.AsNoTracking().SingleOrDefaultAsync(u => u.UserId == d.StudentId && u.Role == UserRole.Student &&
            u.Status == UserStatus.Active && u.UniversityId == d.Event.UniversityId && u.University.Status == UniversityStatus.Active, ct);
        if (user is null) return null;
        var eligible = d.Event.SourceType == "Official"
            ? await _db.ExamEnrollments.AnyAsync(e => e.ExamScheduleId == d.Event.SourceId && e.StudentId == d.StudentId && e.Status == ExamEnrollmentStatus.Registered &&
                e.ExamSchedule.ResultsReleasedAt != null && e.ExamSchedule.ExamSubject.Subject.UniversityId == d.Event.UniversityId, ct)
            : await _db.Set<PracticeAttempt>().AnyAsync(a => a.Participant.PracticeSessionId == d.Event.SourceId && a.Participant.StudentId == d.StudentId &&
                a.SubmittedAt != null && a.Participant.Session.ReleasedAt != null && a.Participant.Session.ExamPaper.ExamSubject.Subject.UniversityId == d.Event.UniversityId, ct);
        return eligible ? user : null;
    }
    public async Task SaveNotificationAsync(ResultReleaseDelivery d, string title, string content, string url, DateTimeOffset now, CancellationToken ct)
    {
        var key = $"results:{d.DeliveryId:D}";
        if (!await _db.Notifications.AnyAsync(n => n.DeduplicationKey == key, ct))
        {
            var notification = new Notification
            {
                UniversityId = d.Event.UniversityId, CreatedBy = d.Event.ReleasedBy, Title = title, Content = content,
                NotificationType = NotificationType.ResultsReleased, RelatedEntityType = d.Event.SourceType == "Official" ? "ExamSchedule" : "PracticeSession",
                RelatedEntityId = d.Event.SourceId, ActionUrl = url, DeduplicationKey = key,
                AudienceConfig = System.Text.Json.JsonSerializer.Serialize(new { type = "Users", userIds = new[] { d.StudentId }, roles = Array.Empty<string>() }),
                Status = NotificationStatus.Published, PublishedAt = now, CreatedAt = now, UpdatedAt = now
            };
            _db.Add(notification);
            _db.Add(new UserNotification { Notification = notification, NotificationId = notification.NotificationId, UserId = d.StudentId, ReceivedAt = now });
        }
        await CompleteAsync(d, "Sent", null, null, now, ct);
    }
    public async Task CompleteAsync(ResultReleaseDelivery d, string status, string? reason, string? providerId, DateTimeOffset now, CancellationToken ct)
    {
        d.Status = status; d.FailureCode = reason; d.ProviderMessageId = providerId; d.LeaseUntil = null;
        d.PublishedAt = null;
        if (status == "Pending") d.AvailableAt = now.AddSeconds(Math.Min(1800, 30 * Math.Pow(2, d.Attempts - 1)));
        else d.CompletedAt = now;
        await _db.SaveChangesAsync(ct);
    }
    public ValueTask DisposeAsync() => _db.DisposeAsync();
}
