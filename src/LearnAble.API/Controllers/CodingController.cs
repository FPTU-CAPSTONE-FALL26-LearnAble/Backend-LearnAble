using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.Coding;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController, ApiVersion("1.0"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/questions/{id:guid}/coding")]
[Authorize(Roles = "Lecturer")]
public sealed class CodingQuestionController(CodingQuestionService questions) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<CodingQuestionDefinition?>>> Get(Guid id, CancellationToken token) =>
        Ok(ApiResponse<CodingQuestionDefinition?>.Ok(await questions.GetAsync(id, token)));

    [HttpPut]
    [RequestSizeLimit(1_048_576)]
    public async Task<ActionResult<ApiResponse<CodingQuestionDefinition>>> Put(Guid id,
        CodingConfigurationRequestModel request, CancellationToken token) =>
        Ok(ApiResponse<CodingQuestionDefinition>.Ok(await questions.SaveAsync(id, request.ToServiceDto(), token)));

    [HttpPost("validate")]
    public async Task<IActionResult> Validate(Guid id, CancellationToken token)
    {
        await questions.ValidateAsync(id, token);
        return NoContent();
    }
}

[ApiController, ApiVersion("1.0"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}")]
[Authorize(Roles = "Student")]
public sealed class CodingAttemptController(IExamAttemptService exams, IPracticeService practice, CodingJobService jobs) : ControllerBase
{
    private const string Official = "exam-attempts/{attemptId:guid}/questions/{questionId:guid}";
    private const string Practice = "me/practice-sessions/{sessionId:guid}/attempts/{attemptId:guid}/questions/{questionId:guid}";
    private Guid StudentId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpPost(Official + "/code-runs")]
    public async Task<IActionResult> OfficialRun(Guid attemptId, Guid questionId, CodingJobRequestModel request, CancellationToken token) =>
        Accepted(ApiResponse<CodingJobDto>.Ok(await exams.EnqueueCodeAsync(attemptId, questionId, StudentId,
            request.OperationId, request.ExpectedRevision, true, token)));

    [HttpPost(Official + "/code-submissions")]
    public async Task<IActionResult> OfficialSubmit(Guid attemptId, Guid questionId, CodingJobRequestModel request, CancellationToken token) =>
        Accepted(ApiResponse<CodingJobDto>.Ok(await exams.EnqueueCodeAsync(attemptId, questionId, StudentId,
            request.OperationId, request.ExpectedRevision, false, token)));

    [HttpPost(Practice + "/code-runs")]
    public async Task<IActionResult> PracticeRun(Guid sessionId, Guid attemptId, Guid questionId,
        CodingJobRequestModel request, CancellationToken token) =>
        Accepted(ApiResponse<CodingJobDto>.Ok(await practice.EnqueueCodeAsync(sessionId, attemptId, questionId,
            request.OperationId, request.ExpectedRevision, true, token)));

    [HttpPost(Practice + "/code-submissions")]
    public async Task<IActionResult> PracticeSubmit(Guid sessionId, Guid attemptId, Guid questionId,
        CodingJobRequestModel request, CancellationToken token) =>
        Accepted(ApiResponse<CodingJobDto>.Ok(await practice.EnqueueCodeAsync(sessionId, attemptId, questionId,
            request.OperationId, request.ExpectedRevision, false, token)));

    [HttpGet("me/coding-jobs/{id:guid}")]
    public async Task<IActionResult> Poll(Guid id, CancellationToken token) =>
        Ok(ApiResponse<CodingJobDto>.Ok(await jobs.StudentJobAsync(id, token)));

    [HttpGet(Official + "/code-submissions")]
    public async Task<IActionResult> OfficialHistory(Guid attemptId, Guid questionId, CancellationToken token) =>
        Ok(ApiResponse<IReadOnlyList<CodingJobDto>>.Ok(await jobs.StudentHistoryAsync(attemptId, false, questionId, token)));

    [HttpGet(Practice + "/code-submissions")]
    public async Task<IActionResult> PracticeHistory(Guid sessionId, Guid attemptId, Guid questionId, CancellationToken token) =>
        Ok(ApiResponse<IReadOnlyList<CodingJobDto>>.Ok(await jobs.StudentHistoryAsync(attemptId, true, questionId, token, sessionId)));
}

[ApiController, ApiVersion("1.0"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/coding/languages")]
[Authorize(Roles = "Student,Lecturer")]
public sealed class CodingLanguagesController(CodingLanguageRegistry languages, IJudge0Client judge) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Languages(CancellationToken token)
    {
        try
        {
            var available = await languages.AvailableAsync(judge, token);
            return Ok(ApiResponse<string[]>.Ok(available.Keys.ToArray()));
        }
        catch (Judge0Exception)
        {
            return StatusCode(503, ApiResponse<string[]>.Fail("Coding runtimes are temporarily unavailable."));
        }
    }
}

[ApiController, ApiVersion("1.0"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/coding-jobs")]
[Authorize(Roles = "Lecturer,Examiner")]
public sealed class CodingOperationsController(CodingJobService jobs) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(Guid attemptId, bool practice, CancellationToken token) =>
        Ok(ApiResponse<IReadOnlyList<CodingOperatorJobDto>>.Ok(await jobs.OperatorJobsAsync(attemptId, practice, token)));

    [HttpPost("{id:guid}/retry")]
    public async Task<IActionResult> Retry(Guid id, CancellationToken token) =>
        Accepted(ApiResponse<CodingJobDto>.Ok(await jobs.RetryAsync(id, token)));
}
