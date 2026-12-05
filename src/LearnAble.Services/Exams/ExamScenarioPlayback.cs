using System.Text.Json;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
namespace LearnAble.BE.Services.Exams;

public static class ExamScenarioPlayback
{
    public static async Task<ExamScenarioView?> ReadAttemptAsync(string? json, Guid? versionId, IExamSnapshotReader? reader,
        Func<ExamAudio, Task<AttemptPlaybackDto?>> playback, CancellationToken ct)
    {
        if (versionId.HasValue && reader is not null)
        {
            var snapshot = (await reader.ReadAsync(versionId.Value, ct)).Scenario;
            return snapshot is null ? null : new ExamScenarioView(snapshot.Content, snapshot.Instructions, snapshot.PreserveQuestionOrder,
                snapshot.Audio is null ? null : await playback(snapshot.Audio));
        }
        return await ReadAsync(json, playback);
    }

    public static async Task<ExamScenarioView?> ReadAsync(string? json, Func<ExamAudio, Task<AttemptPlaybackDto?>> playback)
    {
        if (string.IsNullOrWhiteSpace(json)) { return null; }
        var snapshot = JsonSerializer.Deserialize<ExamScenarioSnapshot>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (snapshot is null) { return null; }
        return new(snapshot.Content, snapshot.Instructions, snapshot.PreserveQuestionOrder,
            snapshot.Audio is null ? null : await playback(snapshot.Audio));
    }
}
