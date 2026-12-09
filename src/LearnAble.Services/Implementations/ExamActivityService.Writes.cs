using System.Security.Cryptography;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamActivityService
{
    private ActivitySessionDto MapSession(ExamActivitySession session, ExamAttempt attempt)
    {
        return new(session.SessionId, attempt.AttemptId, session.ClientSessionId, session.SchemaVersion, Now(),
            session.ClientStartedAt, session.TimelineAnchorAt, session.TimeBasis, session.ExpiresAt, UploadDeadline(attempt));
    }

    public Task<ActivitySessionDto> CreateSessionAsync(Guid attemptId, CreateActivitySessionRequest request, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            Require(request.ClientSessionId != Guid.Empty && request.SchemaVersion == 1 && request.ClientStartedAt != default,
                "INVALID_ACTIVITY_SESSION", "A clientSessionId, clientStartedAt and schemaVersion 1 are required.", ExamActivityError.InvalidRequest);
            await using var transaction = await _repository.BeginWriteAsync(attemptId, cancellationToken);
            var attempt = await AuthorizeAsync(attemptId, true, cancellationToken);
            var sessions = await _repository.GetSessionsAsync(attemptId, cancellationToken);
            var existing = sessions.SingleOrDefault(session => session.ClientSessionId == request.ClientSessionId);
            var clientStart = Normalize(request.ClientStartedAt);
            if (existing is not null)
            {
                Require(existing.ClientStartedAt == clientStart && existing.SchemaVersion == request.SchemaVersion,
                    "ACTIVITY_SESSION_CONFLICT", "This clientSessionId was registered with different data.");
                return MapSession(existing, attempt);
            }
            UploadAllowed(attempt);
            Require(sessions.Count < 20, "ACTIVITY_SESSION_LIMIT", "This attempt has reached its activity-session limit.");
            var now = Now();
            var end = CaptureEnd(attempt) < now ? CaptureEnd(attempt) : now;
            DateTimeOffset? anchor = null;
            var basis = "Unknown";
            if (Math.Abs((clientStart - now).TotalSeconds) <= 5 && now <= end)
            {
                anchor = now;
                basis = "ServerAnchored";
            }
            else if (clientStart >= attempt.StartedAt && clientStart <= end)
            {
                anchor = clientStart;
                basis = "ClientReported";
            }
            var session = new ExamActivitySession
            {
                AttemptId = attemptId,
                UniversityId = attempt.Enrollment.Student.AppUser.UniversityId!.Value,
                ClientSessionId = request.ClientSessionId,
                ClientStartedAt = clientStart,
                ServerStartedAt = now,
                TimelineAnchorAt = anchor,
                TimeBasis = basis,
                LastReceivedAt = now,
                SchemaVersion = request.SchemaVersion,
                ExpiresAt = attempt.ShiftEndsAt.AddDays(attempt.ActivityRetentionDays)
            };
            _repository.AddSession(session);
            Audit(session.SessionId, "StartActivitySession", attemptId);
            await _repository.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return MapSession(session, attempt);
        });
    }

    private static ExamActivityLog Prepare(Guid attemptId, ExamActivitySession session, ActivityEventRequest request)
    {
        Require(request is not null && request.ClientEventId != Guid.Empty && request.SequenceNumber is > 0 and <= 1000000000 &&
            request.ClientElapsedMs is >= 0 and <= 604800000 && request.OccurredAt != default,
            "INVALID_ACTIVITY_EVENT", "An event needs a UUID, positive sequence, timestamp and bounded elapsed time.", ExamActivityError.InvalidRequest);
        Require(ExamActivityEventCodes.TryParse(request!.EventType, out var type), "INVALID_ACTIVITY_EVENT_TYPE",
            "Use an eventType returned by activity-policy.", ExamActivityError.InvalidRequest);
        var metadata = ExamActivityMetadata.Validate(type, request.Metadata);
        var occurred = Normalize(request.OccurredAt);
        var canonical = JsonSerializer.SerializeToUtf8Bytes(new
        {
            sessionId = session.SessionId,
            request.ClientEventId,
            request.SequenceNumber,
            eventType = type.ToCode(),
            occurredAt = occurred,
            request.ClientElapsedMs,
            metadata = metadata.Json
        });
        return new ExamActivityLog
        {
            AttemptId = attemptId,
            SessionId = session.SessionId,
            ClientEventId = request.ClientEventId,
            SequenceNumber = request.SequenceNumber,
            EventType = type,
            OccurredAt = occurred,
            ClientElapsedMs = request.ClientElapsedMs,
            ExamQuestionId = metadata.QuestionId,
            Metadata = metadata.Json,
            EventHash = Convert.ToHexString(SHA256.HashData(canonical)).ToLowerInvariant()
        };
    }

    private static void SetTiming(ExamActivityLog activity, ExamActivitySession session, ExamAttempt attempt, DateTimeOffset now)
    {
        Require(activity.ClientElapsedMs <= (attempt.DeadlineAt - attempt.StartedAt).TotalMilliseconds + 120000,
            "INVALID_ACTIVITY_TIME", "Elapsed time exceeds the exam capture window.", ExamActivityError.InvalidRequest);
        activity.ReceivedAt = now;
        if (!session.TimelineAnchorAt.HasValue)
        {
            return;
        }
        var estimate = session.TimelineAnchorAt.Value.AddMilliseconds(activity.ClientElapsedMs);
        var end = CaptureEnd(attempt) < now ? CaptureEnd(attempt) : now;
        Require(estimate >= attempt.StartedAt && estimate <= end.AddSeconds(2), "INVALID_ACTIVITY_TIME",
            "The event falls outside the exam capture window.", ExamActivityError.InvalidRequest);
        // Wall-clock jumps cannot produce an apparently precise recording seek position.
        if (Math.Abs((activity.OccurredAt - estimate).TotalSeconds) > 120)
        {
            return;
        }
        activity.AttemptOffsetMs = (long)(estimate - attempt.StartedAt).TotalMilliseconds;
        activity.TimeBasis = session.TimeBasis;
    }

    public Task<ActivityBatchDto> AppendAsync(Guid attemptId, ActivityBatchRequest request, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            Require(request.SessionId != Guid.Empty && request.Events is { Count: >= 1 and <= 100 },
                "INVALID_ACTIVITY_BATCH", "Use a sessionId and 1..100 events.", ExamActivityError.InvalidRequest);
            await using var transaction = await _repository.BeginWriteAsync(attemptId, cancellationToken);
            var attempt = await AuthorizeAsync(attemptId, true, cancellationToken);
            var session = (await _repository.GetSessionsAsync(attemptId, cancellationToken)).SingleOrDefault(item => item.SessionId == request.SessionId) ?? throw Missing();
            var events = request.Events!.Select(item => Prepare(attemptId, session, item)).ToList();
            Require(events.Select(item => item.ClientEventId).Distinct().Count() == events.Count &&
                events.Select(item => item.SequenceNumber).Distinct().Count() == events.Count,
                "INVALID_ACTIVITY_BATCH", "Do not repeat event IDs or sequence numbers within a batch.", ExamActivityError.InvalidRequest);
            var stored = await _repository.GetDuplicatesAsync(attemptId, session.SessionId,
                events.Select(item => item.ClientEventId).ToList(), events.Select(item => item.SequenceNumber).ToList(), cancellationToken);
            var accepted = new List<ExamActivityLog>();
            var duplicates = new List<Guid>();
            var now = Now();
            var questionIds = await _repository.GetQuestionIdsAsync(attemptId, cancellationToken);
            foreach (var activity in events)
            {
                var matches = stored.Where(item => item.ClientEventId == activity.ClientEventId ||
                    (item.SessionId == activity.SessionId && item.SequenceNumber == activity.SequenceNumber)).ToList();
                if (matches.Count > 0)
                {
                    Require(matches.Count == 1 && matches[0].EventHash == activity.EventHash,
                        "ACTIVITY_EVENT_CONFLICT", "An event ID or sequence number already has different content.");
                    duplicates.Add(activity.ClientEventId);
                    continue;
                }
                Require(!activity.ExamQuestionId.HasValue || questionIds.Contains(activity.ExamQuestionId.Value),
                    "INVALID_ACTIVITY_QUESTION", "The question does not belong to this attempt's snapshot.", ExamActivityError.InvalidRequest);
                SetTiming(activity, session, attempt, now);
                accepted.Add(activity);
            }
            if (accepted.Count > 0)
            {
                UploadAllowed(attempt);
                Require(await _repository.CountAsync(attemptId, cancellationToken) + accepted.Count <= 100000,
                    "ACTIVITY_EVENT_LIMIT", "This attempt has reached its activity-event limit.");
                session.LastReceivedAt = now;
                _repository.AddEvents(accepted);
                // All validation precedes a single save; the transaction covers events and session state together.
                await _repository.SaveChangesAsync(cancellationToken);
            }
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return new ActivityBatchDto(accepted.Select(item => item.ClientEventId).ToList(), duplicates, now);
        });
    }
}
