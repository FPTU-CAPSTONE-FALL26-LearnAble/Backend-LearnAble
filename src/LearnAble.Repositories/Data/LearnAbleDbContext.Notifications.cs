using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace LearnAble.BE.Repositories;

public partial class LearnAbleDbContext
{
    private AppUser? _notificationActor;
    private Dictionary<Guid, Notification> _notificationParents = new();
    private HashSet<Guid> _notificationPublishingParents = new();
    private Dictionary<Guid, AppUser> _notificationRecipients = new();

    private async Task PrepareNotificationValidationAsync(List<EntityEntry> changes, CancellationToken ct)
    {
        _notificationActor = null;
        _notificationRecipients.Clear();
        _notificationParents.Clear();
        _notificationPublishingParents.Clear();
        if (!changes.Any(entry => entry.Entity is Notification or UserNotification))
        {
            return;
        }
        foreach (var parentEntry in changes.Where(entry => entry.Entity is Notification))
        {
            var parent = (Notification)parentEntry.Entity;
            _notificationParents[parent.NotificationId] = parent;
            if (parent.Status == NotificationStatus.Published && (parentEntry.State == EntityState.Added ||
                (parentEntry.State == EntityState.Modified && (NotificationStatus)parentEntry.OriginalValues[nameof(Notification.Status)]! == NotificationStatus.Draft)))
            {
                _notificationPublishingParents.Add(parent.NotificationId);
            }
        }
        _notificationActor = await AppUsers.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(user => user.UserId == _universityContext!.UserId, ct);
        var ids = changes.Where(entry => entry.State == EntityState.Added).Select(entry => entry.Entity)
            .OfType<UserNotification>().Select(receipt => receipt.UserId).Distinct().ToArray();
        _notificationRecipients = await AppUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(user => ids.Contains(user.UserId)).ToDictionaryAsync(user => user.UserId, ct);
    }

    private async Task ValidateNotificationWriteAsync(EntityEntry entry, CancellationToken ct)
    {
        var actor = _notificationActor;
        if (actor is null || actor.Status != UserStatus.Active ||
            (actor.Role == UserRole.Admin) != SystemAdministrator ||
            (!SystemAdministrator && actor.UniversityId != CurrentUniversityId))
        {
            throw new UniversityAccessException("An active authenticated account in the notification scope is required.");
        }
        if (entry.Entity is Notification notification)
        {
            var practiceSubmission = notification.NotificationType == NotificationType.PracticeSubmissionNeedsGrading;
            var allowedSchool = SystemAdministrator ? notification.UniversityId is null : notification.UniversityId == CurrentUniversityId;
            if (!allowedSchool || (!practiceSubmission && actor.Role is not (UserRole.Admin or UserRole.Staff or UserRole.Examiner)))
            {
                throw new UniversityAccessException("Notification management is outside this account's scope.");
            }
            var original = entry.State == EntityState.Added ? null : await entry.GetDatabaseValuesAsync(ct);
            if (original is not null)
            {
                if (!Equals(original[nameof(Notification.UniversityId)], notification.UniversityId) ||
                    !Equals(original[nameof(Notification.CreatedBy)], notification.CreatedBy))
                {
                    throw new UniversityAccessException("Notification owner and university are immutable.");
                }
                var oldStatus = (NotificationStatus)original[nameof(Notification.Status)]!;
                if (entry.State == EntityState.Deleted && oldStatus != NotificationStatus.Draft)
                {
                    throw new UniversityAccessException("Only Draft notifications can be deleted.");
                }
                if (oldStatus != NotificationStatus.Draft)
                {
                    var allowed = new[] { nameof(Notification.Status), nameof(Notification.UpdatedAt), nameof(Notification.Revision) };
                    if (notification.Status != NotificationStatus.Archived || entry.Properties.Any(property =>
                        !allowed.Contains(property.Metadata.Name) && !Equals(property.CurrentValue, original[property.Metadata.Name])))
                    {
                        throw new UniversityAccessException("Published notification content and recipients are immutable.");
                    }
                }
            }
            if (entry.State == EntityState.Added && notification.CreatedBy != actor.UserId)
            {
                throw new UniversityAccessException("Notification creator must be the authenticated actor.");
            }
            if (practiceSubmission)
            {
                var attempt = ChangeTracker.Entries<PracticeAttempt>().Select(e => e.Entity)
                    .SingleOrDefault(a => a.PracticeAttemptId == notification.RelatedEntityId);
                var session = attempt?.Participant?.Session;
                if (entry.State != EntityState.Added || actor.Role != UserRole.Student ||
                    notification.RelatedEntityType != "PracticeAttempt" || attempt?.SubmittedAt is null ||
                    attempt.Participant.StudentId != actor.UserId || session is null ||
                    session.ExamPaper.ExamSubject.Subject.UniversityId != actor.UniversityId ||
                    notification.Status != NotificationStatus.Published || notification.PublishedAt is null ||
                    notification.DeduplicationKey != $"practice-attempt:{attempt.PracticeAttemptId:D}:submitted" ||
                    notification.CreatedBy != actor.UserId)
                    throw new UniversityAccessException("Invalid practice submission notification.");
            }
            else if (notification.NotificationType == NotificationType.ExamSchedulePublished)
            {
                if (actor.Role != UserRole.Examiner || notification.RelatedEntityType != "ExamSchedule" || !notification.RelatedEntityId.HasValue || notification.UniversityId is null)
                {
                    throw new UniversityAccessException("Only the exam workflow can create this scoped notification.");
                }
                var scheduleSchool = await ExamSchedules.IgnoreQueryFilters().Where(schedule => schedule.ExamScheduleId == notification.RelatedEntityId)
                    .Select(schedule => schedule.ExamSubject.Subject.UniversityId).SingleOrDefaultAsync(ct);
                if (scheduleSchool != notification.UniversityId)
                {
                    throw new UniversityAccessException("Related exam schedule must belong to the same university.");
                }
            }
            else if (actor.Role == UserRole.Examiner || notification.RelatedEntityType is not null || notification.RelatedEntityId is not null)
            {
                throw new UniversityAccessException("Manual announcements cannot impersonate exam events.");
            }
            return;
        }
        var receipt = (UserNotification)entry.Entity;
        if (entry.State == EntityState.Added)
        {
            if (!_notificationPublishingParents.Contains(receipt.NotificationId) || !_notificationParents.TryGetValue(receipt.NotificationId, out var parent))
            {
                throw new UniversityAccessException("Recipients can only be added in the notification publication transaction.");
            }
            var practiceReceipt = parent.NotificationType == NotificationType.PracticeSubmissionNeedsGrading &&
                actor.Role == UserRole.Student && _notificationRecipients.TryGetValue(receipt.UserId, out var lecturer) &&
                lecturer.Role == UserRole.Lecturer &&
                ChangeTracker.Entries<PracticeAttempt>().Select(e => e.Entity).Any(attempt =>
                    attempt.PracticeAttemptId == parent.RelatedEntityId &&
                    attempt.Participant.Session.ExamPaper.ExamSubject.CreatedBy == receipt.UserId);
            if (!(practiceReceipt || actor.Role is UserRole.Admin or UserRole.Staff or UserRole.Examiner) || parent.Status != NotificationStatus.Published ||
                (SystemAdministrator ? parent.UniversityId is not null : parent.UniversityId != CurrentUniversityId) ||
                !_notificationRecipients.TryGetValue(receipt.UserId, out var user) || user.Status != UserStatus.Active ||
                (parent.UniversityId.HasValue && (user.UniversityId != parent.UniversityId || user.Role == UserRole.Admin)) || receipt.ReadAt.HasValue)
            {
                throw new UniversityAccessException("Invalid notification recipient or scope.");
            }
            return;
        }
        var stored = await entry.GetDatabaseValuesAsync(ct);
        if (stored is null || entry.State != EntityState.Modified || receipt.UserId != actor.UserId ||
            entry.Properties.Any(property => property.Metadata.Name != nameof(UserNotification.ReadAt) && !Equals(property.CurrentValue, stored[property.Metadata.Name])) ||
            !receipt.ReadAt.HasValue || receipt.ReadAt < receipt.ReceivedAt ||
            (stored[nameof(UserNotification.ReadAt)] is DateTimeOffset readAt && readAt != receipt.ReadAt))
        {
            throw new UniversityAccessException("Only the recipient may mark their own notification read; receipt history is immutable.");
        }
    }
}
