using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController, ApiVersion("1.0"), Authorize(Roles = "Lecturer")]
[Route("api/v{version:apiVersion}/lecturer/practice-activities")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LecturerPracticeActivitiesController(IPracticeSelfPacedService service) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<PracticeActivityResponseModel>), 201)]
    public async Task<IActionResult> Create(PracticeActivityRequestModel request, CancellationToken ct) => StatusCode(201,
        ApiResponse<PracticeActivityResponseModel>.Ok((await service.CreateActivityAsync(new(request.ExamPaperId, request.Name, request.DurationMinutes, request.ShowAnswers, request.AccessScope), ct)).ToResponseModel()));
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResponseModel<PracticeActivityResponseModel>>), 200)]
    public async Task<IActionResult> List([FromQuery] PracticeActivityQueryModel query, CancellationToken ct) => Ok(
        ApiResponse<PagedResponseModel<PracticeActivityResponseModel>>.Ok((await service.ActivitiesAsync(false, query.ToServiceDto(), ct)).ToSchedulingResponse(x => x.ToResponseModel())));
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<PracticeActivityResponseModel>), 200)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) => Ok(ApiResponse<PracticeActivityResponseModel>.Ok((await service.ActivityAsync(id, false, ct)).ToResponseModel()));
    [HttpPatch("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<PracticeActivityResponseModel>), 200)]
    public async Task<IActionResult> Update(Guid id, PracticeActivityUpdateModel request, CancellationToken ct) => Ok(ApiResponse<PracticeActivityResponseModel>.Ok(
        (await service.UpdateActivityAsync(id, new(request.ExpectedRevision, request.Name, request.DurationMinutes, request.ShowAnswers, request.AccessScope), ct)).ToResponseModel()));
    [HttpPost("{id:guid}/publish")]
    [ProducesResponseType(typeof(ApiResponse<PracticeActivityResponseModel>), 200)]
    public async Task<IActionResult> Publish(Guid id, PracticeRevisionRequestModel request, CancellationToken ct) => Ok(ApiResponse<PracticeActivityResponseModel>.Ok(
        (await service.PublishActivityAsync(id, new(request.ExpectedRevision, "publish"), true, ct)).ToResponseModel()));
    [HttpPost("{id:guid}/unpublish")]
    [ProducesResponseType(typeof(ApiResponse<PracticeActivityResponseModel>), 200)]
    public async Task<IActionResult> Unpublish(Guid id, PracticeRevisionRequestModel request, CancellationToken ct) => Ok(ApiResponse<PracticeActivityResponseModel>.Ok(
        (await service.PublishActivityAsync(id, new(request.ExpectedRevision, "unpublish"), false, ct)).ToResponseModel()));
    [HttpGet("{id:guid}/attempts")]
    [ProducesResponseType(typeof(ApiResponse<PagedResponseModel<PracticeAttemptHistoryResponseModel>>), 200)]
    public async Task<IActionResult> Attempts(Guid id, [FromQuery] PracticeActivityQueryModel query, CancellationToken ct) => Ok(
        ApiResponse<PagedResponseModel<PracticeAttemptHistoryResponseModel>>.Ok((await service.HistorySelfPacedAsync(id, false, query.ToServiceDto(), ct)).ToSchedulingResponse(x => x.ToResponseModel())));
}

[ApiController, ApiVersion("1.0"), Authorize(Roles = "Student")]
[Route("api/v{version:apiVersion}/me/practice-activities")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StudentPracticeActivitiesController(IPracticeSelfPacedService service) : ControllerBase
{
    [HttpGet("{id:guid}/progress")]
    [ProducesResponseType(typeof(ApiResponse<PracticeProgressResponseModel>), 200)]
    public async Task<IActionResult> Progress(Guid id, CancellationToken ct) => Ok(ApiResponse<PracticeProgressResponseModel>.Ok((await service.ProgressSelfPacedAsync(id, ct)).ToResponseModel()));
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResponseModel<PracticeActivityResponseModel>>), 200)]
    public async Task<IActionResult> List([FromQuery] PracticeActivityQueryModel query, CancellationToken ct) => Ok(
        ApiResponse<PagedResponseModel<PracticeActivityResponseModel>>.Ok((await service.ActivitiesAsync(true, query.ToServiceDto(), ct)).ToSchedulingResponse(x => x.ToResponseModel())));
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<PracticeActivityResponseModel>), 200)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) => Ok(ApiResponse<PracticeActivityResponseModel>.Ok((await service.ActivityAsync(id, true, ct)).ToResponseModel()));
    [HttpPost("{id:guid}/attempts")]
    [ProducesResponseType(typeof(ApiResponse<PracticeAttemptResponseModel>), 201)]
    [ProducesResponseType(typeof(ApiResponse<PracticeActiveAttemptResponseModel>), 409)]
    public async Task<IActionResult> Start(Guid id, PracticeStartRequestModel request, CancellationToken ct) => StatusCode(201,
        ApiResponse<PracticeAttemptResponseModel>.Ok((await service.StartSelfPacedAsync(id, request.OperationId, ct)).ToResponseModel()));
    [HttpGet("{id:guid}/attempts")]
    [ProducesResponseType(typeof(ApiResponse<PagedResponseModel<PracticeAttemptHistoryResponseModel>>), 200)]
    public async Task<IActionResult> History(Guid id, [FromQuery] PracticeActivityQueryModel query, CancellationToken ct) => Ok(
        ApiResponse<PagedResponseModel<PracticeAttemptHistoryResponseModel>>.Ok((await service.HistorySelfPacedAsync(id, true, query.ToServiceDto(), ct)).ToSchedulingResponse(x => x.ToResponseModel())));
}
