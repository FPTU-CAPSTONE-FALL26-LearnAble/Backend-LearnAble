namespace LearnAble.BE.Services.Exams;

public static class ExamScheduleTimeRules
{
    public static bool EntryWindowFits(DateTimeOffset startsAt, DateTimeOffset endsAt, DateTimeOffset opensAt, DateTimeOffset closesAt)
    {
        return startsAt < endsAt && opensAt >= startsAt && opensAt < closesAt && closesAt <= endsAt;
    }

    public static bool DurationFits(DateTimeOffset endsAt, DateTimeOffset closesAt, int durationMinutes, int extraMinutes)
    {
        return (endsAt - closesAt).TotalMinutes >= (long)durationMinutes + extraMinutes;
    }

    public static bool WithinSemester(DateTimeOffset startsAt, DateTimeOffset endsAt, DateOnly semesterStart, DateOnly semesterEnd)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
        var first = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(startsAt, zone).DateTime);
        var last = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(endsAt, zone).DateTime);
        return first >= semesterStart && last <= semesterEnd;
    }
}
