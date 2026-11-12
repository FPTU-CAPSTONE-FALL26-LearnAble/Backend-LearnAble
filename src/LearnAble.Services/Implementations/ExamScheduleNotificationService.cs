using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
public sealed class ExamScheduleNotificationService : IExamScheduleNotificationService
{
    private readonly INotificationRepository _notifications;
    private readonly IExamSchedulingRepository _scheduling;
    private readonly IUniversityAccessContext _scope;
    private readonly TimeProvider _time;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };
    public ExamScheduleNotificationService(
        INotificationRepository notifications,
        IExamSchedulingRepository scheduling,
        IUniversityAccessContext scope,
        TimeProvider time
    )
    {
        _notifications = notifications;
        _scheduling = scheduling;
        _scope = scope;
        _time = time;
    }

    public async Task StagePublishedAsync(Guid scheduleId, bool newlyPublished, CancellationToken cancellationToken)
    {
        var actor = _scope.UserId.HasValue ? await _notifications.GetActorAsync(_scope.UserId.Value, cancellationToken) : null;
        if (actor is null || actor.Role != UserRole.Examiner || actor.Status != UserStatus.Active || actor.UniversityId != _scope.UniversityId)
        {
            throw new AccessDeniedException("An active Examiner in this university must publish the schedule.");
        }

        // Successful retries must not reset dates, resend or retroactively backfill old schedules.
        if (!newlyPublished)
        {
            return;
        }

        var schedule = await _scheduling.GetScheduleAsync(scheduleId, cancellationToken) ?? throw new ExamSchedulingException(ExamSchedulingError.NotFound, "Schedule not found in this university.");
        if (schedule.ExamSubject.Subject.UniversityId != actor.UniversityId)
        {
            throw new AccessDeniedException("Schedule is outside this university.");
        }

        // Lock order is always scheduling first, then notification. No nested transaction.
        await _notifications.LockForWriteAsync(cancellationToken);
        var key = $"exam-schedule:{scheduleId:D}:published";
        if (await _notifications.GetByDeduplicationKeyAsync(key, cancellationToken)is not null)
        {
            return;
        }

        var enrollments = await _scheduling.GetEnrollmentsAsync(scheduleId, cancellationToken);
        var invigilators = await _scheduling.GetInvigilatorsAsync(scheduleId, cancellationToken);
        var ids = enrollments.Where(enrollment => enrollment.Status == ExamEnrollmentStatus.Registered).Select(enrollment => enrollment.StudentId).Concat(invigilators.Where(assignment => assignment.Status == InvigilatorAssignmentStatus.Assigned).Select(assignment => assignment.LecturerId)).Distinct().Order().ToList();
        if (ids.Count == 0)
        {
            throw new ExamSchedulingException(ExamSchedulingError.Conflict, "No recipients for the published schedule.");
        }

        var now = _time.GetUtcNow();
        now = now.AddTicks(-(now.Ticks % 10));
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
        var startsAt = TimeZoneInfo.ConvertTime(schedule.ExamShift.StartsAt, zone).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
        var endsAt = TimeZoneInfo.ConvertTime(schedule.ExamShift.EndsAt, zone).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
        var entity = new Notification
        {
            UniversityId = actor.UniversityId,
            CreatedBy = actor.UserId,
            Title = "Exam schedule published",
            Content = $"{schedule.ExamSubject.Name}. Room: {schedule.EffectiveRoom.Name} ({schedule.EffectiveRoom.RoomCode}). Time: {startsAt} - {endsAt} (UTC+07:00).",
            NotificationType = NotificationType.ExamSchedulePublished,
            RelatedEntityType = "ExamSchedule",
            RelatedEntityId = scheduleId,
            ActionUrl = $"/exam-schedules/{scheduleId:D}",
            DeduplicationKey = key,
            AudienceConfig = JsonSerializer.Serialize(new NotificationAudienceDto(Enums.NotificationAudienceType.Users, ids, []), Json),
            Status = NotificationStatus.Published,
            PublishedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        _notifications.Add(entity);
        _notifications.AddRecipients(ids.Select(userId => new UserNotification { NotificationId = entity.NotificationId, Notification = entity, UserId = userId, ReceivedAt = now }));
    }
}
