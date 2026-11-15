using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

// Deliberately excludes key streams, clipboard contents, answers, file paths and window titles.
internal static class ExamActivityMetadata
{
    public static (string Json, Guid? QuestionId) Validate(ExamActivityEventType type, JsonElement metadata)
    {
        if (metadata.ValueKind == JsonValueKind.Undefined)
        {
            metadata = JsonSerializer.SerializeToElement(new { });
        }
        InvalidIf(metadata.ValueKind != JsonValueKind.Object || Encoding.UTF8.GetByteCount(metadata.GetRawText()) > 2048);
        var fields = new SortedDictionary<string, string>(StringComparer.Ordinal);
        Guid? questionId = null;
        foreach (var property in metadata.EnumerateObject())
        {
            InvalidIf(fields.ContainsKey(property.Name) || property.Value.ValueKind != JsonValueKind.String);
            var value = property.Value.GetString()!;
            var allowed = false;
            switch (property.Name)
            {
                case "attemptQuestionId" when type is ExamActivityEventType.QuestionOpened or ExamActivityEventType.AnswerChanged:
                    allowed = Guid.TryParse(value, out var question) && question != Guid.Empty;
                    if (allowed)
                    {
                        questionId = question;
                        value = question.ToString("D");
                    }
                    break;
                case "answerOperationId" when type == ExamActivityEventType.AnswerChanged:
                case "ruleId" when type is ExamActivityEventType.MonitoredAppStarted or ExamActivityEventType.MonitoredAppStopped:
                    allowed = Guid.TryParse(value, out var identifier) && identifier != Guid.Empty;
                    if (allowed)
                    {
                        value = identifier.ToString("D");
                    }
                    break;
                case "shortcut" when type == ExamActivityEventType.KeyShortcutUsed:
                    allowed = value is "CTRL_C" or "CTRL_V" or "CTRL_X" or "CTRL_A" or "ALT_TAB" or "ALT_F4" or "WIN_KEY" or "PRINT_SCREEN" or "CMD_C" or "CMD_V" or "CMD_X" or "CMD_TAB";
                    break;
                case "outcome" when type is ExamActivityEventType.KeyShortcutUsed or ExamActivityEventType.CopyAttempted or ExamActivityEventType.PasteAttempted or ExamActivityEventType.CutAttempted:
                    allowed = value is "Allowed" or "Blocked" or "Observed";
                    break;
                case "processName" when IsProcess(type):
                    allowed = value.Length is >= 1 and <= 128 && !string.IsNullOrWhiteSpace(value) && Regex.IsMatch(value, @"^[\p{L}\p{N} ._\-]+$", RegexOptions.CultureInvariant);
                    break;
                case "platform" when IsProcess(type):
                    allowed = value is "Windows" or "macOS" or "Linux";
                    break;
                case "reasonCode":
                    allowed = type switch
                    {
                        ExamActivityEventType.NetworkDisconnected or ExamActivityEventType.NetworkReconnected => value is "Offline" or "Timeout" or "ConnectionLost" or "Unknown",
                        ExamActivityEventType.CameraUnavailable => value is "DeviceMissing" or "PermissionDenied" or "DeviceBusy" or "DeviceDisconnected" or "Unknown",
                        ExamActivityEventType.RecordingInterrupted => value is "EncoderError" or "StorageFull" or "DeviceLost" or "AppSuspended" or "Unknown",
                        ExamActivityEventType.AppSessionRecovered => value is "AppRestart" or "CrashRecovery" or "Reconnect" or "Unknown",
                        ExamActivityEventType.AppSessionEnded => value is "Submitted" or "DeadlineReached" or "AppClosed" or "Unknown",
                        _ => false
                    };
                    break;
            }
            InvalidIf(!allowed);
            fields.Add(property.Name, value);
        }
        if (type is ExamActivityEventType.QuestionOpened or ExamActivityEventType.AnswerChanged)
        {
            InvalidIf(!questionId.HasValue);
        }
        if (IsProcess(type))
        {
            InvalidIf(!fields.ContainsKey("processName"));
        }
        if (type == ExamActivityEventType.KeyShortcutUsed)
        {
            InvalidIf(!fields.ContainsKey("shortcut"));
        }
        if (type is ExamActivityEventType.KeyShortcutUsed or ExamActivityEventType.CopyAttempted or ExamActivityEventType.PasteAttempted or ExamActivityEventType.CutAttempted)
        {
            InvalidIf(!fields.ContainsKey("outcome"));
        }
        if (type is ExamActivityEventType.CameraUnavailable or ExamActivityEventType.RecordingInterrupted)
        {
            InvalidIf(!fields.ContainsKey("reasonCode"));
        }
        var json = JsonSerializer.Serialize(fields);
        InvalidIf(Encoding.UTF8.GetByteCount(json) > 2048);
        return (json, questionId);
    }

    private static bool IsProcess(ExamActivityEventType type)
    {
        return type is ExamActivityEventType.ForegroundAppChanged or ExamActivityEventType.MonitoredAppStarted or ExamActivityEventType.MonitoredAppStopped;
    }

    private static void InvalidIf(bool invalid)
    {
        if (invalid)
        {
            throw new ExamActivityException(ExamActivityError.InvalidRequest, "INVALID_ACTIVITY_METADATA", "Metadata must match the event's allowed fields and values (maximum 2048 UTF-8 bytes).");
        }
    }
}
