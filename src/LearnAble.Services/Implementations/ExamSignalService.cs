using System.Security.Cryptography;
using System.Text;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
namespace LearnAble.BE.Services.Implementations;

public sealed class ExamSignalService(IExamSignalRepository repository, TimeProvider time,
    IOptions<ExamSignalSettings> settings, ILogger<ExamSignalService> logger) : IExamSignalService
{
    public async Task ProcessAsync(DateTimeOffset healthySince, CancellationToken token)
    {
        var now = time.GetUtcNow();
        var cutoff = now.AddSeconds(-settings.Value.LossThresholdSeconds);
        foreach (var attemptId in await repository.CandidatesAsync(cutoff, healthySince, now, token))
        {
            try
            {
                await ProcessAttemptAsync(attemptId, healthySince, token);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError("Signal incident processing failed for {AttemptId} ({ErrorType}); resetting detection baseline.", attemptId, exception.GetType().Name);
                // Let the worker reset its healthy baseline instead of interpreting a backend failure as student inactivity.
                throw;
            }
        }
    }

    private async Task ProcessAttemptAsync(Guid attemptId, DateTimeOffset healthySince, CancellationToken token)
    {
        await using var transaction = await repository.BeginAsync(attemptId, token);
        var attempt = await repository.AttemptAsync(attemptId, token);
        var state = await repository.StateAsync(attemptId, token);
        if (attempt is null || state is null)
        {
            return;
        }
        var now = time.GetUtcNow();
        var incident = await repository.OpenIncidentAsync(attemptId, token);
        var active = attempt.Status == ExamAttemptStatus.Active && attempt.DeadlineAt > now &&
            attempt.Enrollment.Status == ExamEnrollmentStatus.Registered && attempt.Enrollment.ExamSchedule.Status == ExamScheduleStatus.Open;
        if (incident is not null)
        {
            if (state.LastSeenAt > incident.LastSeenAt)
            {
                incident.RecoveredAt = state.LastSeenAt;
            }
            else if (!active)
            {
                incident.EndedAt = attempt.FinalizedAt ?? attempt.SubmittedAt ?? (attempt.DeadlineAt <= now ? attempt.DeadlineAt : now);
            }
        }
        // A new event is created only on a later pass after closing the previous episode.
        else if (active && state.LastSeenAt >= healthySince && state.LastSeenAt <= now.AddSeconds(-settings.Value.LossThresholdSeconds))
        {
            incident = new ExamAttemptSignalIncident { AttemptId = attemptId, LastSeenAt = state.LastSeenAt, DetectedAt = now };
            repository.AddIncident(incident);
            var schedule = attempt.Enrollment.ExamSchedule;
            if (schedule.OpenedAt.HasValue && !schedule.ResultsReleasedAt.HasValue &&
                attempt.IntegrityReview?.Status != ExamIntegrityStatus.Invalidated && !await repository.GradingStartedAsync(attemptId, token))
            {
                var review = attempt.IntegrityReview;
                if (review is null)
                {
                    review = new ExamAttemptIntegrityReview { AttemptId = attemptId, UniversityId = schedule.ExamSubject.Subject.UniversityId, CreatedAt = now };
                    repository.AddReview(review);
                }
                review.Status = ExamIntegrityStatus.PendingReview;
                review.Revision = Guid.NewGuid();
                review.UpdatedAt = now;
                review.ResolvedAt = null;
                review.ResolvedBy = null;
                review.DecisionReason = null;
                var entry = new ExamAttemptIntegrityEvent
                {
                    AttemptId = attemptId, OperationId = incident.IncidentId, Source = "System", ReasonCode = "APP_SIGNAL_LOST", ActorId = null,
                    EventType = ExamIntegrityEventType.Reported, ReportKind = ExamIntegrityReportKind.Suspected,
                    Reason = "Application signal lost during the exam; review logs and recording before deciding.",
                    AttemptOffsetMs = Math.Max(0, (long)(state.LastSeenAt - attempt.StartedAt).TotalMilliseconds), CreatedAt = now,
                    RequestHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{attemptId}:{state.LastSeenAt:O}:APP_SIGNAL_LOST"))).ToLowerInvariant()
                };
                repository.AddEvent(entry);
                incident.IntegrityEventId = entry.EventId;
                schedule.ResultsRevision = Guid.NewGuid();
            }
        }
        await repository.SaveAsync(token);
        if (transaction is not null)
        {
            await transaction.CommitAsync(token);
        }
    }
}
