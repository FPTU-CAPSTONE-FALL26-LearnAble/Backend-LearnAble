using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController, ApiVersion("1.0"), Authorize(Roles = "Student")]
[Route("api/v{version:apiVersion}/me/practice-attempts")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StudentPracticeAttemptsController(IPracticeSelfPacedService service) : ControllerBase
{
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<PracticeAttemptResponseModel>), 200)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) => Ok(ApiResponse<PracticeAttemptResponseModel>.Ok((await service.SelfPacedAttemptAsync(id, ct)).ToResponseModel()));
    [HttpPut("{id:guid}/answers")]
    [ProducesResponseType(typeof(ApiResponse<PracticeAnswerSavedResponseModel>), 200)]
    public async Task<IActionResult> Save(Guid id, FinalAnswerRequestModel request, CancellationToken ct) => Ok(ApiResponse<PracticeAnswerSavedResponseModel>.Ok((await service.SaveSelfPacedAsync(id, request.ToServiceDto(), ct)).ToResponseModel()));
    [HttpPost("{id:guid}/submit")]
    [ProducesResponseType(typeof(ApiResponse<PracticeAttemptResponseModel>), 200)]
    public async Task<IActionResult> Submit(Guid id, SubmitAttemptRequestModel request, CancellationToken ct) => Ok(ApiResponse<PracticeAttemptResponseModel>.Ok((await service.SubmitSelfPacedAsync(id, request.ToServiceDto(), ct)).ToResponseModel()));
    [HttpPost("{id:guid}/abandon")]
    [ProducesResponseType(typeof(ApiResponse<PracticeAttemptResponseModel>), 200)]
    public async Task<IActionResult> Abandon(Guid id, PracticeAbandonRequestModel request, CancellationToken ct) => Ok(ApiResponse<PracticeAttemptResponseModel>.Ok((await service.AbandonSelfPacedAsync(id, new(request.OperationId, request.ExpectedRevision), ct)).ToResponseModel()));
    [HttpGet("{id:guid}/result")]
    [ProducesResponseType(typeof(ApiResponse<PracticeStudentResultResponseModel>), 200)]
    public async Task<IActionResult> Result(Guid id, CancellationToken ct) => Ok(ApiResponse<PracticeStudentResultResponseModel>.Ok((await service.ResultSelfPacedAsync(id, ct)).ToResponseModel()));
}

[ApiController, ApiVersion("1.0"), Authorize(Roles = "Lecturer")]
[Route("api/v{version:apiVersion}/lecturer/practice-attempts")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LecturerPracticeAttemptsController(IPracticeSelfPacedService service) : ControllerBase
{
    [HttpGet("{id:guid}/grading")]
    [ProducesResponseType(typeof(ApiResponse<PracticeGradingResponseModel>), 200)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) => Ok(ApiResponse<PracticeGradingResponseModel>.Ok((await service.GradingSelfPacedAsync(id, ct)).ToResponseModel()));
    [HttpPut("{id:guid}/grading/{questionId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<PracticeGradingResponseModel>), 200)]
    public async Task<IActionResult> Grade(Guid id, Guid questionId, PracticeGradeRequestModel request, CancellationToken ct) => Ok(ApiResponse<PracticeGradingResponseModel>.Ok((await service.GradeSelfPacedAsync(id, questionId, request.ToServiceDto(), ct)).ToResponseModel()));
}
