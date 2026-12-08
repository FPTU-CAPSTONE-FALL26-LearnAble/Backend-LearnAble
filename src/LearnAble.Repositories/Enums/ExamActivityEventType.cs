namespace LearnAble.BE.Repositories.Enums;

public enum ExamActivityEventType
{
    AppSessionStarted,
    AppSessionRecovered,
    AppSessionEnded,
    QuestionOpened,
    AnswerChanged,
    SubmitRequested,
    ExamWindowFocusLost,
    ExamWindowFocusGained,
    ExamWindowMinimized,
    ExamWindowRestored,
    FullscreenExited,
    FullscreenEntered,
    KeyShortcutUsed,
    CopyAttempted,
    PasteAttempted,
    CutAttempted,
    ForegroundAppChanged,
    MonitoredAppStarted,
    MonitoredAppStopped,
    NetworkDisconnected,
    NetworkReconnected,
    CameraUnavailable,
    CameraRestored,
    RecordingInterrupted,
    RecordingResumed,
    PersonNotDetected,
    PersonDetected,
    MultiplePersonsDetected,
    MultiplePersonsCleared
}

public static class ExamActivityEventCodes
{
    private static readonly IReadOnlyDictionary<ExamActivityEventType, string> Codes = new Dictionary<ExamActivityEventType, string>
    {
        [ExamActivityEventType.AppSessionStarted] = "APP_SESSION_STARTED",
        [ExamActivityEventType.AppSessionRecovered] = "APP_SESSION_RECOVERED",
        [ExamActivityEventType.AppSessionEnded] = "APP_SESSION_ENDED",
        [ExamActivityEventType.QuestionOpened] = "QUESTION_OPENED",
        [ExamActivityEventType.AnswerChanged] = "ANSWER_CHANGED",
        [ExamActivityEventType.SubmitRequested] = "SUBMIT_REQUESTED",
        [ExamActivityEventType.ExamWindowFocusLost] = "EXAM_WINDOW_FOCUS_LOST",
        [ExamActivityEventType.ExamWindowFocusGained] = "EXAM_WINDOW_FOCUS_GAINED",
        [ExamActivityEventType.ExamWindowMinimized] = "EXAM_WINDOW_MINIMIZED",
        [ExamActivityEventType.ExamWindowRestored] = "EXAM_WINDOW_RESTORED",
        [ExamActivityEventType.FullscreenExited] = "FULLSCREEN_EXITED",
        [ExamActivityEventType.FullscreenEntered] = "FULLSCREEN_ENTERED",
        [ExamActivityEventType.KeyShortcutUsed] = "KEY_SHORTCUT_USED",
        [ExamActivityEventType.CopyAttempted] = "COPY_ATTEMPTED",
        [ExamActivityEventType.PasteAttempted] = "PASTE_ATTEMPTED",
        [ExamActivityEventType.CutAttempted] = "CUT_ATTEMPTED",
        [ExamActivityEventType.ForegroundAppChanged] = "FOREGROUND_APP_CHANGED",
        [ExamActivityEventType.MonitoredAppStarted] = "MONITORED_APP_STARTED",
        [ExamActivityEventType.MonitoredAppStopped] = "MONITORED_APP_STOPPED",
        [ExamActivityEventType.NetworkDisconnected] = "NETWORK_DISCONNECTED",
        [ExamActivityEventType.NetworkReconnected] = "NETWORK_RECONNECTED",
        [ExamActivityEventType.CameraUnavailable] = "CAMERA_UNAVAILABLE",
        [ExamActivityEventType.CameraRestored] = "CAMERA_RESTORED",
        [ExamActivityEventType.RecordingInterrupted] = "RECORDING_INTERRUPTED",
        [ExamActivityEventType.RecordingResumed] = "RECORDING_RESUMED",
        [ExamActivityEventType.PersonNotDetected] = "PERSON_NOT_DETECTED",
        [ExamActivityEventType.PersonDetected] = "PERSON_DETECTED",
        [ExamActivityEventType.MultiplePersonsDetected] = "MULTIPLE_PERSONS_DETECTED",
        [ExamActivityEventType.MultiplePersonsCleared] = "MULTIPLE_PERSONS_CLEARED"
    };
    private static readonly IReadOnlyDictionary<string, ExamActivityEventType> Types =
        Codes.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

    public static IReadOnlyList<string> All { get; } = Codes.Values.Order(StringComparer.Ordinal).ToArray();

    public static string ToCode(this ExamActivityEventType type)
    {
        return Codes[type];
    }

    public static bool TryParse(string? code, out ExamActivityEventType type)
    {
        type = default;
        return code is not null && Types.TryGetValue(code, out type);
    }

    public static ExamActivityEventType Parse(string code)
    {
        return Types[code];
    }
}
