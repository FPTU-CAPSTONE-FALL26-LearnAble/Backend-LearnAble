using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using E = LearnAble.BE.Services.Enums;
namespace LearnAble.BE.Services.Implementations;
public sealed partial class PracticeService
{
    private Task<ExamScenarioView?> ScenarioView(string? snapshot, CancellationToken ct) =>
        Exams.ExamScenarioPlayback.ReadAsync(snapshot, async audio =>
        {
            var expires = Now.AddMinutes(10);
            return new AttemptPlaybackDto(await storage.GetReadUrlAsync(audio.Bucket, audio.ObjectKey, expires, ct), expires);
        });
    private static PracticeResultRow Result(PracticeSession session, PracticeParticipant participant, PracticeAttempt? selected = null)
    {
        var attempt = selected ?? participant.Attempt;
        var questions = Frozen(attempt?.SnapshotJson ?? session.SnapshotJson);
        var maximum = questions.Sum(x => x.MaxScore);
        var submitted = attempt?.SubmittedAt is not null;
        var essays = questions.Where(x => x.Snapshot.QuestionType == E.QuestionType.Essay).Select(x => x.QuestionId).ToHashSet();
        var codingQuestions = questions.Where(question => question.Snapshot.QuestionType == E.QuestionType.Coding)
            .Select(question => question.QuestionId).ToHashSet();
        var codingScores = submitted ? codingQuestions.Select(id => PracticeCodingScore(attempt!, id)).ToList() : [];
        var codingPending = codingScores.Any(score => !score.HasValue);
        decimal? auto = submitted && !codingPending
            ? attempt!.Answers.Where(answer => !essays.Contains(answer.QuestionId) && !codingQuestions.Contains(answer.QuestionId))
                .Sum(answer => answer.Score ?? 0) + codingScores.Sum()
            : null;
        decimal? manual = submitted && essays.All(id => attempt!.Answers.Any(a => a.QuestionId == id && a.Score.HasValue))
            ? attempt!.Answers.Where(x => essays.Contains(x.QuestionId)).Sum(x => x.Score ?? 0) : null;
        decimal? total = auto.HasValue && manual.HasValue ? auto + manual : null;
        return new(participant.StudentId, participant.Student.UserCode, participant.Student.FullName, attempt?.PracticeAttemptId,
            attempt is null ? "NotStarted" : submitted ? "Submitted" : "Active", attempt?.StartedAt, attempt?.SubmittedAt, attempt?.DeadlineAt,
            attempt?.SubmissionReason, !submitted ? "NotGraded" : codingPending ? "CodingPending" : total.HasValue ? "Complete" : "NeedsManual", auto, manual, total, maximum,
            total.HasValue && maximum > 0 ? decimal.Round(total.Value / maximum * 10, 2) : null, total.HasValue ? total >= (session.Mode == "SelfPaced" ? attempt!.PassScore : session.PassScore) : null);
    }
    private static decimal? PracticeCodingScore(PracticeAttempt attempt, Guid questionId) =>
        Coding.CodingJobService.FinalScore(attempt.CodingSubmissions.Where(job => job.QuestionId == questionId));

    private static List<ExamQuestionGradeDto> GradeRows(PracticeAttempt attempt) => Frozen(attempt.SnapshotJson).Select(q =>
    {
        var answer = attempt.Answers.SingleOrDefault(a => a.QuestionId == q.QuestionId);
        var payload = answer is null ? null : JsonSerializer.Deserialize<AnswerPayloadDto>(answer.PayloadJson, Json);
        return new ExamQuestionGradeDto(q.QuestionId, q.Position, q.Snapshot.QuestionType, q.Snapshot.Content, payload?.Text,
            q.Snapshot.ReferenceAnswer, q.Snapshot.GradingCriteria, q.MaxScore, q.Snapshot.QuestionType == E.QuestionType.Coding
                ? PracticeCodingScore(attempt, q.QuestionId) : answer?.Score,
            q.Snapshot.QuestionType == E.QuestionType.Essay ? E.ExamGradingMethod.Manual : E.ExamGradingMethod.Automatic,
            answer?.GradedBy, answer?.GradedAt, answer?.Feedback, q.Snapshot.Options.Select(o => new ExamGradingOptionDto(o.OptionId, o.OriginalDisplayOrder, o.Content, o.IsCorrect)).ToList(),
            payload?.SelectedOptionIds ?? [], null, q.Snapshot.AnswerFormat);
    }).ToList();
    private async Task<List<ExamQuestionGradeDto>> GradeRowsWithImages(PracticeAttempt attempt, CancellationToken token)
    {
        var rows = GradeRows(attempt);
        var snapshots = Frozen(attempt.SnapshotJson).ToDictionary(x => x.QuestionId);
        var expires = Now.AddMinutes(10);
        for (var index = 0; index < rows.Count; index++)
        {
            var images = new List<ExamImageView>();
            foreach (var image in snapshots[rows[index].AttemptQuestionId].Snapshot.Images ?? [])
                images.Add(new(image.ImageId, image.Description, image.DisplayOrder, image.Width, image.Height, image.Asset.ContentType,
                    await storage.GetReadUrlAsync(image.Asset.Bucket, image.Asset.ObjectKey, expires, token), expires));
            rows[index] = rows[index] with { Images = images };
        }
        return rows;
    }
    public Task<PracticeResultsDto> ResultsAsync(Guid id, CancellationToken token) => InSession(id, false, (s, _, _) =>
        Task.FromResult(new PracticeResultsDto(Map(s), s.Participants.OrderBy(p => p.Student.UserCode).Select(p => Result(s, p)).ToList())), token, write: false);
    public Task<PracticeGradingDto> GradingAsync(Guid id, Guid attemptId, CancellationToken token) => InSession(id, false, async (s, _, _) =>
    {
        var attempt = s.Participants.Select(x => x.Attempt).SingleOrDefault(x => x?.PracticeAttemptId == attemptId);
        Require(attempt?.SubmittedAt is not null, "Submitted attempt not found.", ExamError.NotFound);
        return new PracticeGradingDto(attemptId, s.Revision, await GradeRowsWithImages(attempt!, token), await ScenarioView(attempt!.ScenarioSnapshot, token));
    }, token, write: false);
    public Task<PracticeGradingDto> GradeAsync(Guid id, Guid attemptId, Guid questionId, PracticeGradeRequest request, CancellationToken token) => InSession(id, false, async (s, actor, previous) =>
    {
        Revision(request.ExpectedRevision, previous);
        Require(s.ReleasedAt is null, "Released grades are immutable.");
        var attempt = s.Participants.Select(x => x.Attempt).SingleOrDefault(x => x?.PracticeAttemptId == attemptId);
        Require(attempt?.SubmittedAt is not null, "Submitted attempt not found.", ExamError.NotFound);
        var question = Frozen(attempt!.SnapshotJson).SingleOrDefault(q => q.QuestionId == questionId);
        Require(question?.Snapshot.QuestionType == E.QuestionType.Essay, "Select an essay question.", ExamError.InvalidRequest);
        Require(request.Score >= 0 && request.Score <= question!.MaxScore && decimal.Round(request.Score, 2) == request.Score && request.Feedback?.Length is not > 2000,
            "Score or feedback is invalid.", ExamError.InvalidRequest);
        var answer = attempt.Answers.Single(a => a.QuestionId == questionId);
        answer.Score = request.Score; answer.Feedback = request.Feedback; answer.GradedBy = actor; answer.GradedAt = Now;
        Audit(s, actor, "GradePracticeEssay");
        return new PracticeGradingDto(attemptId, s.Revision, await GradeRowsWithImages(attempt, token), await ScenarioView(attempt.ScenarioSnapshot, token));
    }, token);
    public Task<PracticeSessionDto> ReleaseAsync(Guid id, PracticeReleaseRequest request, CancellationToken token) => InSession(id, false, async (s, actor, previous) =>
    {
        Revision(request.ExpectedRevision, previous);
        Require(Status(s) == "Closed" && s.Participants.Where(p => p.Attempt is not null).All(p => Result(s, p).GradingStatus == "Complete"),
            "Close the session and finish grading every submitted attempt before release.");
        Require(s.ReleasedAt is null, "Results have already been released.");
        s.ReleasedAt = Now; s.ShowAnswers = request.ShowAnswers;
        if (resultReleases is not null) await resultReleases.StagePracticeAsync(s, actor, token);
        Audit(s, actor, "ReleasePracticeResults");
        return Map(s);
    }, token);
    public Task<PracticeStudentResultDto> StudentResultAsync(Guid id, CancellationToken token) => InSession(id, true, async (s, actor, _) =>
    {
        Require(s.ReleasedAt is not null, "Results have not been released.");
        var participant = s.Participants.Single(x => x.StudentId == actor);
        return new PracticeStudentResultDto(Result(s, participant),
            s.ShowAnswers && participant.Attempt is not null ? await GradeRowsWithImages(participant.Attempt, token) : null,
            s.ShowAnswers ? await ScenarioView(participant.Attempt?.ScenarioSnapshot ?? s.ScenarioSnapshot, token) : null);
    }, token, write: false);
    public Task<PracticeReportFile> ExportAsync(Guid id, CancellationToken token) => InSession(id, false, (session, _, _) =>
    {
        var report = new PracticeResultsDto(Map(session), session.Participants.OrderBy(p => p.Student.UserCode).Select(p => Result(session, p)).ToList());
        using var workbook = new XLWorkbook();
        var overview = workbook.AddWorksheet("Overview");
        var rows = report.Students;
        var complete = rows.Where(x => x.TotalScore.HasValue).ToList();
        var metrics = new (string, object?)[]
        {
            ("Practice session", report.Session.Name), ("Subject code", session.ExamPaper.ExamSubject.Subject.SubjectCode),
            ("Subject name", session.ExamPaper.ExamSubject.Subject.SubjectNameEn), ("Exam name", session.ExamPaper.ExamSubject.Name),
            ("Paper code", session.ExamPaper.PaperCode), ("Duration (minutes)", session.DurationMinutes), ("Pass score", session.PassScore), ("Session ID", id.ToString()), ("Status", report.Session.Status),
            ("Opens at (UTC+7)", report.Session.OpensAt), ("Closes at (UTC+7)", report.Session.ClosesAt),
            ("Registered students", rows.Count), ("Not started", rows.Count(x => x.Participation == "NotStarted")),
            ("Active attempts", rows.Count(x => x.Participation == "Active")), ("Submitted attempts", rows.Count(x => x.Participation == "Submitted")),
            ("Needs manual grading", rows.Count(x => x.GradingStatus == "NeedsManual")), ("Grading complete", complete.Count),
            ("Average score /10", complete.Count == 0 ? null : complete.Average(x => x.ScoreOnTen)),
            ("Passed", complete.Count(x => x.Passed == true)), ("Failed", complete.Count(x => x.Passed == false)),
            ("Results released", report.Session.ReleasedAt is not null), ("Generated at (UTC+7)", Now)
        };
        for (var i = 0; i < metrics.Length; i++) { Cell(overview.Cell(i + 1, 1), metrics[i].Item1); Cell(overview.Cell(i + 1, 2), metrics[i].Item2); }
        var sheet = workbook.AddWorksheet("Student Results");
        var headers = new[] { "Student code", "Student name", "Student ID", "Attempt ID", "Participation", "Started at (UTC+7)", "Submitted at (UTC+7)",
            "Deadline (UTC+7)", "Submission reason", "Grading status", "Automatic score", "Manual score", "Total score", "Maximum score", "Score /10", "Outcome" };
        for (var i = 0; i < headers.Length; i++) Cell(sheet.Cell(1, i + 1), headers[i]);
        for (var r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            object?[] values = [row.StudentCode, row.StudentName, row.StudentId.ToString(), row.AttemptId?.ToString(), row.Participation, row.StartedAt,
                row.SubmittedAt, row.DeadlineAt, row.SubmissionReason, row.GradingStatus, row.AutoScore, row.ManualScore, row.TotalScore, row.MaxScore,
                row.ScoreOnTen, row.Passed.HasValue ? row.Passed.Value ? "Passed" : "Failed" : "NotDetermined"];
            for (var c = 0; c < values.Length; c++) Cell(sheet.Cell(r + 2, c + 1), values[c]);
        }
        sheet.Range(1, 1, rows.Count + 1, headers.Length).SetAutoFilter();
        var distribution = workbook.AddWorksheet("Score Distribution");
        Cell(distribution.Cell(1, 1), "Score range /10"); Cell(distribution.Cell(1, 2), "Students (grading complete only)");
        for (var bucket = 0; bucket < 10; bucket++)
        {
            Cell(distribution.Cell(bucket + 2, 1), bucket == 9 ? "9–10" : $"{bucket}–<{bucket + 1}");
            Cell(distribution.Cell(bucket + 2, 2), complete.Count(x => x.ScoreOnTen >= bucket && (bucket == 9 ? x.ScoreOnTen <= 10 : x.ScoreOnTen < bucket + 1)));
        }
        var statistics = workbook.AddWorksheet("Question Statistics");
        string[] statHeaders = ["Question number", "Question ID", "Question type", "Maximum score", "Submitted responses", "Graded responses", "Average score", "Full credit"];
        for (var c = 0; c < statHeaders.Length; c++) Cell(statistics.Cell(1, c + 1), statHeaders[c]);
        foreach (var question in Frozen(session.SnapshotJson))
        {
            var answers = session.Participants.Where(p => p.Attempt?.SubmittedAt is not null).SelectMany(p => p.Attempt!.Answers)
                .Where(a => a.QuestionId == question.QuestionId).ToList();
            var graded = answers.Where(a => a.Score.HasValue).ToList();
            object?[] values = [question.Position, question.QuestionId.ToString(), question.Snapshot.QuestionType.ToString(), question.MaxScore,
                answers.Count(a => a.Revision > 0), graded.Count, graded.Count == 0 ? null : graded.Average(a => a.Score), graded.Count(a => a.Score == question.MaxScore)];
            for (var c = 0; c < values.Length; c++) Cell(statistics.Cell(question.Position + 1, c + 1), values[c]);
        }
        foreach (var page in workbook.Worksheets)
        {
            page.Row(1).Style.Font.Bold = true; page.SheetView.FreezeRows(1); page.Columns().AdjustToContents(10, 55);
        }
        using var output = new MemoryStream(); workbook.SaveAs(output);
        return Task.FromResult(new PracticeReportFile(output.ToArray(), $"LearnAble_Practice_{id:N}.xlsx"));
    }, token, write: false);
    private static void Cell(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null: break;
            case DateTimeOffset date: cell.Value = date.ToOffset(TimeSpan.FromHours(7)).DateTime; cell.Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss"; break;
            case decimal number: cell.Value = number; break;
            case int count: cell.Value = count; break;
            case bool flag: cell.Value = flag; break;
            default: cell.Value = Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""; break;
        }
    }
}
