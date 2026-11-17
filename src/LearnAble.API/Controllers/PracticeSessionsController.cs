using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace LearnAble.BE.API.Controllers;

[ApiController, ApiVersion("1.0"), Authorize(Roles = "Lecturer")]
[Route("api/v{version:apiVersion}/lecturer/practice-sessions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PracticeSessionsController(IPracticeService service) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ApiResponse<PracticeSessionResponseModel>>> Create(CreatePracticeSessionRequestModel request, CancellationToken token) =>
        StatusCode(201, ApiResponse<PracticeSessionResponseModel>.Ok((await service.CreateAsync(request.ToServiceDto(), token)).ToResponseModel()));
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<PracticeSessionResponseModel>>>> List(CancellationToken token) => Ok(ApiResponse<List<PracticeSessionResponseModel>>.Ok((await service.ListAsync(false, token)).Select(x => x.ToResponseModel()).ToList()));
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<PracticeResultsResponseModel>>> Get(Guid id, CancellationToken token) => Ok(ApiResponse<PracticeResultsResponseModel>.Ok((await service.ResultsAsync(id, token)).ToResponseModel()));
    [HttpPut("{id:guid}/students")]
    public async Task<ActionResult<ApiResponse<PracticeSessionResponseModel>>> Students(Guid id, SetPracticeStudentsRequestModel request, CancellationToken token) =>
        Ok(ApiResponse<PracticeSessionResponseModel>.Ok((await service.SetStudentsAsync(id, request.ToServiceDto(), token)).ToResponseModel()));
    [HttpPost("{id:guid}/transition")]
    public async Task<ActionResult<ApiResponse<PracticeSessionResponseModel>>> Transition(Guid id, PracticeTransitionRequestModel request, CancellationToken token) =>
        Ok(ApiResponse<PracticeSessionResponseModel>.Ok((await service.TransitionAsync(id, request.ToServiceDto(), token)).ToResponseModel()));
    [HttpGet("{id:guid}/results")]
    public async Task<ActionResult<ApiResponse<PracticeResultsResponseModel>>> Results(Guid id, CancellationToken token) => Ok(ApiResponse<PracticeResultsResponseModel>.Ok((await service.ResultsAsync(id, token)).ToResponseModel()));
    [HttpPost("{id:guid}/results/release")]
    public async Task<ActionResult<ApiResponse<PracticeSessionResponseModel>>> Release(Guid id, PracticeReleaseRequestModel request, CancellationToken token) =>
        Ok(ApiResponse<PracticeSessionResponseModel>.Ok((await service.ReleaseAsync(id, request.ToServiceDto(), token)).ToResponseModel()));
    [HttpGet("{id:guid}/attempts/{attemptId:guid}/grading")]
    public async Task<ActionResult<ApiResponse<PracticeGradingResponseModel>>> Grading(Guid id, Guid attemptId, CancellationToken token) =>
        Ok(ApiResponse<PracticeGradingResponseModel>.Ok((await service.GradingAsync(id, attemptId, token)).ToResponseModel()));
    [HttpPut("{id:guid}/attempts/{attemptId:guid}/grading/{questionId:guid}")]
    public async Task<ActionResult<ApiResponse<PracticeGradingResponseModel>>> Grade(Guid id, Guid attemptId, Guid questionId, PracticeGradeRequestModel request, CancellationToken token) =>
        Ok(ApiResponse<PracticeGradingResponseModel>.Ok((await service.GradeAsync(id, attemptId, questionId, request.ToServiceDto(), token)).ToResponseModel()));
    [HttpGet("{id:guid}/results/export")]
    public async Task<IActionResult> Export(Guid id, CancellationToken token)
    {
        var report = await service.ExportAsync(id, token);
        return File(report.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", report.FileName);
    }
}
[ApiController, ApiVersion("1.0"), Authorize(Roles = "Student")]
[Route("api/v{version:apiVersion}/me/practice-sessions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StudentPracticeSessionsController(IPracticeService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<PracticeSessionResponseModel>>>> List(CancellationToken token) => Ok(ApiResponse<List<PracticeSessionResponseModel>>.Ok((await service.ListAsync(true, token)).Select(x => x.ToResponseModel()).ToList()));
    [HttpPost("{id:guid}/attempt")]
    public async Task<ActionResult<ApiResponse<PracticeAttemptResponseModel>>> Start(Guid id, CancellationToken token) => Ok(ApiResponse<PracticeAttemptResponseModel>.Ok((await service.AttemptAsync(id, true, token)).ToResponseModel()));
    [HttpGet("{id:guid}/attempt")]
    public async Task<ActionResult<ApiResponse<PracticeAttemptResponseModel>>> Recover(Guid id, CancellationToken token) => Ok(ApiResponse<PracticeAttemptResponseModel>.Ok((await service.AttemptAsync(id, false, token)).ToResponseModel()));
    [HttpPut("{id:guid}/answers")]
    public async Task<ActionResult<ApiResponse<SaveAnswerResponseModel>>> Save(Guid id, FinalAnswerRequestModel request, CancellationToken token) =>
        Ok(ApiResponse<SaveAnswerResponseModel>.Ok((await service.SaveAsync(id, request.ToServiceDto(), token)).ToResponseModel()));
    [HttpPost("{id:guid}/submit")]
    public async Task<ActionResult<ApiResponse<PracticeAttemptResponseModel>>> Submit(Guid id, SubmitAttemptRequestModel request, CancellationToken token) =>
        Ok(ApiResponse<PracticeAttemptResponseModel>.Ok((await service.SubmitAsync(id, request.ToServiceDto(), token)).ToResponseModel()));
    [HttpGet("{id:guid}/result")]
    public async Task<ActionResult<ApiResponse<PracticeStudentResultResponseModel>>> Result(Guid id, CancellationToken token) => Ok(ApiResponse<PracticeStudentResultResponseModel>.Ok((await service.StudentResultAsync(id, token)).ToResponseModel()));
}
