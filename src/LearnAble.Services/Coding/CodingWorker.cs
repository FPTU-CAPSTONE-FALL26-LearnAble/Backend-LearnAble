using System.Text;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LearnAble.BE.Services.Coding;

public sealed class CodingWorker(IServiceScopeFactory scopes, ILogger<CodingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<CodingProcessor>();
                if (await processor.StepAsync(stoppingToken))
                {
                    continue;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning("Coding worker step failed ({ErrorType}).", exception.GetType().Name);
            }

            await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
        }
    }
}

internal sealed class CodingProcessor(ICodingWorkerRepository repository, IJudge0Client judge, IExamSnapshotReader snapshots,
    TimeProvider time, CodingLanguageRegistry languages, Tenancy.CodingWorkerUniversity university)
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(3);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public async Task<bool> StepAsync(CancellationToken stoppingToken)
    {
        var now = time.GetUtcNow();
        var job = await repository.ClaimAsync(now, Lease, stoppingToken);
        return await ExecuteStepAsync(job, false, stoppingToken);
    }

    public async Task<bool> StepAsync(Guid id, long stepVersion, CancellationToken stoppingToken)
    {
        var job = await repository.ClaimStepAsync(id, stepVersion, time.GetUtcNow(), Lease, stoppingToken);
        return await ExecuteStepAsync(job, true, stoppingToken);
    }

    private async Task<bool> ExecuteStepAsync(CodingSubmission? job, bool schedule, CancellationToken stoppingToken)
    {
        if (job is null)
        {
            return false;
        }

        university.UniversityId = job.UniversityId;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(150));
        try
        {
            await ProcessAsync(job, deadline.Token);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested && exception is not OperationCanceledException)
        {
            Fail(job, exception is Judge0Exception judgeFailure ? judgeFailure.Failure.ToString() : "WorkerFailure");
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            Fail(job, "WorkerTimeout");
        }

        job.LeaseId = null;
        job.LeaseUntil = null;
        if (schedule && job.Status != CodingJobStatus.Completed) repository.Schedule(job);
        await repository.SaveAsync(stoppingToken);
        return true;
    }

    private async Task ProcessAsync(CodingSubmission job, CancellationToken token)
    {
        var source = await repository.SnapshotAsync(job, token) ?? throw new InvalidOperationException();
        var snapshot = source.MaxScore.HasValue
            ? await snapshots.ReadQuestionAsync(source.Json, job.QuestionId, token)
            : null;
        var maximum = source.MaxScore;
        if (!maximum.HasValue)
        {
            var question = JsonSerializer.Deserialize<List<PracticeFrozenQuestion>>(source.Json, Json)!
                .Single(item => item.QuestionId == job.QuestionId);
            snapshot = question.Snapshot;
            maximum = question.MaxScore;
        }

        var definition = snapshot?.Coding;
        if (!CodingQuestionRules.IsValid(definition) || !CodingQuestionRules.Allows(definition, job.LanguageCode))
        {
            Fail(job, "InvalidSnapshot");
            return;
        }

        var cases = definition!.TestCases.Select((test, index) => (Test: test, Index: index))
            .Where(item => !job.IsRun || item.Test.IsPublic).ToList();
        var terminal = job.Executions.Where(row => IsVerdict(row.Outcome)).ToDictionary(row => row.TestIndex);
        var next = cases.FindIndex(item => !terminal.ContainsKey(item.Index));
        if (next < 0)
        {
            if (!job.IsRun)
            {
                var passed = cases.Where(item => terminal[item.Index].Outcome == "Accepted").Sum(item => item.Test.Weight);
                job.Score = CodingScoring.Score(maximum.Value, passed, cases.Sum(item => item.Test.Weight));
            }

            job.Status = CodingJobStatus.Completed;
            return;
        }

        var (test, index) = cases[next];
        var current = job.Executions.Where(row => row.TestIndex == index).MaxBy(row => row.AttemptNumber);
        if (current is null || current.Outcome is not null)
        {
            await DispatchAsync(job, definition, test, index, (current?.AttemptNumber ?? 0) + 1, token);
            return;
        }

        if (current.Token is null)
        {
            Fail(job, "DispatchUncertain");
            return;
        }

        await PollAsync(job, current, test, token);
    }

    private async Task DispatchAsync(CodingSubmission job, CodingQuestionDefinition definition, CodingTestCase test,
        int index, int attempt, CancellationToken token)
    {
        var language = await languages.ResolveAsync(job.LanguageCode, judge, token);
        var execution = new CodingExecution
        {
            SubmissionId = job.SubmissionId,
            TestIndex = index,
            AttemptNumber = attempt,
            StartedAt = time.GetUtcNow()
        };
        repository.AddExecution(execution);
        job.Status = CodingJobStatus.Dispatching;
        // Persist intent before the non-idempotent POST. If interrupted, a reclaim
        // can be audited and must never submit this execution automatically.
        job.LeaseUntil = time.GetUtcNow() + Lease;
        await repository.SaveAsync(token);

        try
        {
            var source = job.SourceCode;
            var input = test.Input;
            if (job.LanguageCode == CodingLanguageRegistry.Sqlite)
            {
                // Judge0 SQLite loads a fresh database from its source file and does not read stdin.
                source = ".bail on\n" + test.Input + "\n" + job.SourceCode;
                input = string.Empty;
            }

            execution.Token = await judge.DispatchAsync(new Judge0Execution(language, source, input,
                definition.CpuSeconds, definition.WallSeconds, definition.MemoryKb), token);
        }
        catch (Judge0Exception exception) when (exception.Failure == Judge0Failure.QueueFull)
        {
            execution.Outcome = "QueueRejected";
            job.QueueBackoffs++;
            if (job.QueueBackoffs >= 5)
            {
                Fail(job, "QueueFull");
                return;
            }

            var delay = Math.Max(exception.RetryAfter?.TotalSeconds ?? 5, 5 * Math.Pow(2, job.QueueBackoffs - 1));
            job.NextRunAt = time.GetUtcNow().AddSeconds(Math.Min(delay, 60));
            return;
        }
        catch (Judge0Exception exception)
        {
            execution.Outcome = exception.Failure.ToString();
            Fail(job, execution.Outcome);
            return;
        }

        job.Status = CodingJobStatus.Running;
        job.QueueBackoffs = 0;
        job.NextRunAt = time.GetUtcNow().AddSeconds(1);
    }

    private async Task PollAsync(CodingSubmission job, CodingExecution execution, CodingTestCase test, CancellationToken token)
    {
        var now = time.GetUtcNow();
        try
        {
            var status = await judge.GetStatusAsync(execution.Token!, token);
            if (status is Judge0Status.InQueue or Judge0Status.Processing)
            {
                if (now - execution.StartedAt > TimeSpan.FromMinutes(3))
                {
                    Fail(job, "PollExpired");
                }
                else
                {
                    job.NextRunAt = now.AddSeconds(2);
                }

                return;
            }

            if (status is Judge0Status.InternalError or Judge0Status.ExecutionFormatError)
            {
                execution.Outcome = "JudgeFailure";
                Fail(job, execution.Outcome);
                return;
            }

            var output = status == Judge0Status.Executed || job.IsRun
                ? await judge.GetOutputAsync(execution.Token!, token)
                : null;
            execution.Outcome = status.ToString();
            if (status == Judge0Status.Executed)
            {
                execution.Outcome = CodingScoring.Matches(output?.Stdout, test.ExpectedOutput) ? "Accepted" : "WrongAnswer";
            }
            if (job.IsRun)
            {
                var publicResults = job.PublicResultJson is null
                    ? new List<CodingPublicResult>()
                    : JsonSerializer.Deserialize<List<CodingPublicResult>>(job.PublicResultJson, Json)!;
                publicResults.Add(new CodingPublicResult(execution.Outcome, Preview(output?.Stdout),
                    Preview(output?.Stderr), Preview(output?.CompilationOutput)));
                job.PublicResultJson = JsonSerializer.Serialize(publicResults, Json);
            }

            job.Status = CodingJobStatus.Dispatching;
            job.NextRunAt = time.GetUtcNow();
        }
        catch (Judge0Exception exception) when (exception.Failure is Judge0Failure.Unavailable or Judge0Failure.QueueFull)
        {
            execution.TransientErrors++;
            if (execution.TransientErrors >= 5)
            {
                Fail(job, exception.Failure.ToString());
                return;
            }

            job.NextRunAt = now.AddSeconds(Math.Max(exception.RetryAfter?.TotalSeconds ?? 0, 2 << execution.TransientErrors));
        }
    }

    private static bool IsVerdict(string? value) => value is
        "Accepted" or "WrongAnswer" or "TimeLimitExceeded" or "CompilationError" or "RuntimeError";

    private static string? Preview(byte[]? value)
    {
        if (value is null)
        {
            return null;
        }

        var length = Math.Min(value.Length, 2048);
        return Encoding.UTF8.GetString(value, 0, length);
    }

    private static void Fail(CodingSubmission job, string reason)
    {
        job.Status = CodingJobStatus.InfrastructureFailed;
        job.ErrorCode = reason;
    }
}
