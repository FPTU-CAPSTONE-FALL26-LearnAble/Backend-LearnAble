using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamActivityService
{
    private ActivityVideoDto Video(ExamActivityLog activity, ExamAttempt attempt, List<ActivityVideoReference> references)
    {
        if (!activity.AttemptOffsetMs.HasValue)
        {
            return new("Unsynchronized", null, null, null, "Unknown");
        }
        var eventTime = attempt.StartedAt.AddMilliseconds(activity.AttemptOffsetMs.Value);
        var candidates = references.Where(reference =>
            eventTime >= reference.StartedAt.AddMilliseconds(reference.StartedOffsetMs) &&
            eventTime < reference.StartedAt.AddMilliseconds(reference.StartedOffsetMs + reference.DurationMs)).ToList();
        var ready = candidates.FirstOrDefault(reference => reference.Ready && reference.ExpiresAt > Now());
        if (ready is not null)
        {
            var seek = (long)(eventTime - ready.StartedAt).TotalMilliseconds - ready.StartedOffsetMs;
            return new("Available", ready.RecordingId, ready.SequenceNumber, seek, "Approximate");
        }
        var status = "NotReady";
        if (candidates.Count == 0)
        {
            status = "NoVideo";
        }
        else if (candidates.All(reference => reference.ExpiresAt <= Now()))
        {
            status = "Expired";
        }
        else if (candidates.All(reference => reference.Deleted))
        {
            status = "Deleted";
        }
        return new(status, null, null, null, "Approximate");
    }

    private DateTimeOffset Watermark(DateTimeOffset? value)
    {
        Require(!value.HasValue || value.Value <= Now(), "INVALID_ACTIVITY_FILTER", "asOfReceivedAt cannot be in the future.", ExamActivityError.InvalidRequest);
        return value.HasValue ? Normalize(value.Value) : Now();
    }

    public Task<ActivityPageDto> ListAsync(Guid attemptId, ActivityQuery query, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            var attempt = await AuthorizeAsync(attemptId, false, cancellationToken);
            Require(query.Page is >= 1 and <= 10000 && query.PageSize is >= 1 and <= 100 &&
                (!query.FromOffsetMs.HasValue || query.FromOffsetMs >= 0) && (!query.ToOffsetMs.HasValue || query.ToOffsetMs >= 0) &&
                (!query.FromOffsetMs.HasValue || !query.ToOffsetMs.HasValue || query.FromOffsetMs <= query.ToOffsetMs),
                "INVALID_ACTIVITY_FILTER", "Use valid pagination and a nonnegative offset range.", ExamActivityError.InvalidRequest);
            ExamActivityEventType? type = null;
            if (query.EventType is not null)
            {
                Require(ExamActivityEventCodes.TryParse(query.EventType, out var parsed), "INVALID_ACTIVITY_EVENT_TYPE", "Unknown eventType filter.", ExamActivityError.InvalidRequest);
                type = parsed;
            }
            var asOf = Watermark(query.AsOfReceivedAt);
            var result = await _repository.QueryAsync(attemptId, new ActivityLogFilter(type, query.SessionId, query.FromOffsetMs,
                query.ToOffsetMs, asOf, query.Page, query.PageSize), cancellationToken);
            var videos = await _repository.GetVideoReferencesAsync(attemptId, cancellationToken);
            var items = result.Items.Select(activity => new ActivityEventDto(activity.ActivityId, activity.SessionId, activity.ClientEventId,
                activity.SequenceNumber, activity.EventType.ToCode(), activity.OccurredAt, activity.ReceivedAt, activity.ClientElapsedMs,
                activity.AttemptOffsetMs, activity.TimeBasis, JsonSerializer.Deserialize<JsonElement>(activity.Metadata), Video(activity, attempt, videos))).ToList();
            Audit(attemptId, "ViewExamActivities", attemptId);
            await _repository.SaveChangesAsync(cancellationToken);
            return new ActivityPageDto(new PagedResult<ActivityEventDto>
            {
                Items = items,
                TotalCount = result.TotalCount,
                PageNumber = query.Page,
                PageSize = query.PageSize
            }, asOf);
        });
    }

    public Task<ActivitySummaryDto> SummaryAsync(Guid attemptId, DateTimeOffset? asOfReceivedAt, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            var attempt = await AuthorizeAsync(attemptId, false, cancellationToken);
            var asOf = Watermark(asOfReceivedAt);
            var events = await _repository.GetSequencesAsync(attemptId, asOf, cancellationToken);
            var sessions = await _repository.GetSessionsAsync(attemptId, cancellationToken);
            var summaries = new List<ActivitySessionSummaryDto>();
            foreach (var session in sessions.Where(session => session.ServerStartedAt <= asOf))
            {
                var sequences = events.Where(activity => activity.SessionId == session.SessionId).Select(activity => activity.SequenceNumber).OrderBy(number => number).ToList();
                var gaps = new List<ActivitySequenceRangeDto>();
                long next = 1;
                foreach (var number in sequences)
                {
                    if (number > next)
                    {
                        gaps.Add(new(next, number - 1));
                    }
                    next = number + 1;
                }
                summaries.Add(new(session.SessionId, session.ClientSessionId, session.TimeBasis, sequences.Count, next - 1, gaps));
            }
            Audit(attemptId, "ViewExamActivitySummary", attemptId);
            await _repository.SaveChangesAsync(cancellationToken);
            return new ActivitySummaryDto(attemptId, attempt.ActivityLoggingEnabled, events.Count, asOf,
                events.GroupBy(activity => activity.EventType.ToCode()).ToDictionary(group => group.Key, group => group.Count()), summaries, false);
        });
    }
}
