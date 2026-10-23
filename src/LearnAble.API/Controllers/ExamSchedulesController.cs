using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.API.Models.ResponseModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;
[ApiController]
[ApiVersion("1.0")]
[Authorize(Roles = "Examiner,Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v{version:apiVersion}/examschedules")]
public sealed class ExamSchedulesController : ControllerBase
{
    private readonly IExamSchedulingService _service;
    public ExamSchedulesController(IExamSchedulingService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResponseModel<ExamScheduleResponseModel>>>> GetSchedulesAsync([FromQuery] ExamSchedulingQueryRequestModel query, CancellationToken ct)
    {
        var result = await _service.GetSchedulesAsync(query.ToServiceDto(), ct);
        var response = result.ToSchedulingResponse(x => x.ToResponseModel());
        return Ok(ApiResponse<PagedResponseModel<ExamScheduleResponseModel>>.Ok(response, "Request processed successfully"));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ExamScheduleResponseModel>>> GetScheduleAsync(Guid id, CancellationToken ct)
    {
        var result = await _service.GetScheduleAsync(id, ct);
        var response = result.ToResponseModel();
        return Ok(ApiResponse<ExamScheduleResponseModel>.Ok(response, "Request processed successfully"));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ExamScheduleResponseModel>>> CreateScheduleAsync([FromBody] ExamScheduleRequestModel request, CancellationToken ct)
    {
        var result = await _service.CreateScheduleAsync(request.ToServiceDto(), ct);
        var response = result.ToResponseModel();
        return StatusCode(StatusCodes.Status201Created, ApiResponse<ExamScheduleResponseModel>.Ok(response, "Schedule created successfully"));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ExamScheduleResponseModel>>> UpdateScheduleAsync(Guid id, [FromBody] ExamScheduleRequestModel request, CancellationToken ct)
    {
        var result = await _service.UpdateScheduleAsync(id, request.ToServiceDto(), ct);
        var response = result.ToResponseModel();
        return Ok(ApiResponse<ExamScheduleResponseModel>.Ok(response, "Schedule updated successfully"));
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> DeleteScheduleAsync(Guid id, CancellationToken ct)
    {
        await _service.DeleteScheduleAsync(id, ct);
        return Ok(ApiResponse<object?>.Ok(null, "Schedule deleted successfully"));
    }

    [HttpPatch("{id:guid}/publish")]
    public async Task<ActionResult<ApiResponse<ExamScheduleResponseModel>>> PublishScheduleAsync(Guid id, CancellationToken ct)
    {
        var result = await _service.PublishScheduleAsync(id, ct);
        var response = result.ToResponseModel();
        return Ok(ApiResponse<ExamScheduleResponseModel>.Ok(response, "Schedule published successfully"));
    }

    [HttpPatch("{id:guid}/cancel")]
    public async Task<ActionResult<ApiResponse<ExamScheduleResponseModel>>> CancelScheduleAsync(Guid id, CancellationToken ct)
    {
        var result = await _service.CancelScheduleAsync(id, ct);
        var response = result.ToResponseModel();
        return Ok(ApiResponse<ExamScheduleResponseModel>.Ok(response, "Schedule cancelled successfully"));
    }

    [HttpGet("{id:guid}/enrollments")]
    public async Task<ActionResult<ApiResponse<List<ExamEnrollmentResponseModel>>>> GetEnrollmentsAsync(Guid id, CancellationToken ct)
    {
        var result = await _service.GetEnrollmentsAsync(id, ct);
        var response = result.Select(x => x.ToResponseModel()).ToList();
        return Ok(ApiResponse<List<ExamEnrollmentResponseModel>>.Ok(response, "Request processed successfully"));
    }

    [HttpPost("{id:guid}/enrollments")]
    public async Task<ActionResult<ApiResponse<List<ExamEnrollmentResponseModel>>>> AddEnrollmentsAsync(Guid id, [FromBody] AddExamEnrollmentsRequestModel request, CancellationToken ct)
    {
        var result = await _service.AddEnrollmentsAsync(id, request.ToServiceDto(), ct);
        var response = result.Select(x => x.ToResponseModel()).ToList();
        return StatusCode(StatusCodes.Status201Created, ApiResponse<List<ExamEnrollmentResponseModel>>.Ok(response, "Students enrolled successfully"));
    }

    [HttpPut("{id:guid}/enrollments/{enrollmentId:guid}")]
    public async Task<ActionResult<ApiResponse<ExamEnrollmentResponseModel>>> UpdateEnrollmentAsync(Guid id, Guid enrollmentId, [FromBody] UpdateExamEnrollmentRequestModel request, CancellationToken ct)
    {
        var result = await _service.UpdateEnrollmentAsync(id, enrollmentId, request.ToServiceDto(), ct);
        var response = result.ToResponseModel();
        return Ok(ApiResponse<ExamEnrollmentResponseModel>.Ok(response, "Enrollment updated successfully"));
    }

    [HttpPatch("{id:guid}/enrollments/{enrollmentId:guid}/cancel")]
    public async Task<ActionResult<ApiResponse<object?>>> CancelEnrollmentAsync(Guid id, Guid enrollmentId, CancellationToken ct)
    {
        await _service.CancelEnrollmentAsync(id, enrollmentId, ct);
        return Ok(ApiResponse<object?>.Ok(null, "Enrollment cancelled successfully"));
    }

    [HttpGet("{id:guid}/invigilators")]
    public async Task<ActionResult<ApiResponse<List<InvigilatorAssignmentResponseModel>>>> GetInvigilatorsAsync(Guid id, CancellationToken ct)
    {
        var result = await _service.GetInvigilatorsAsync(id, ct);
        var response = result.Select(x => x.ToResponseModel()).ToList();
        return Ok(ApiResponse<List<InvigilatorAssignmentResponseModel>>.Ok(response, "Request processed successfully"));
    }

    [HttpPut("{id:guid}/invigilators")]
    public async Task<ActionResult<ApiResponse<List<InvigilatorAssignmentResponseModel>>>> SetInvigilatorsAsync(Guid id, [FromBody] SetInvigilatorsRequestModel request, CancellationToken ct)
    {
        var result = await _service.SetInvigilatorsAsync(id, request.ToServiceDto(), ct);
        var response = result.Select(x => x.ToResponseModel()).ToList();
        return Ok(ApiResponse<List<InvigilatorAssignmentResponseModel>>.Ok(response, "Invigilators assigned successfully"));
    }

    [HttpGet("{id:guid}/seating")]
    public async Task<ActionResult<ApiResponse<List<ExamSeatAssignmentResponseModel>>>> GetSeatingAsync(Guid id, CancellationToken ct)
    {
        var result = await _service.GetSeatingAsync(id, ct);
        var response = result.Select(x => x.ToResponseModel()).ToList();
        return Ok(ApiResponse<List<ExamSeatAssignmentResponseModel>>.Ok(response, "Request processed successfully"));
    }

    [HttpPost("{id:guid}/seating/auto-assign")]
    public async Task<ActionResult<ApiResponse<List<ExamSeatAssignmentResponseModel>>>> AllocateSeatsAsync(Guid id, CancellationToken ct)
    {
        var result = await _service.AllocateSeatsAsync(id, ct);
        var response = result.Select(x => x.ToResponseModel()).ToList();
        return Ok(ApiResponse<List<ExamSeatAssignmentResponseModel>>.Ok(response, "Seats assigned successfully"));
    }

    [HttpPost("check-conflicts")]
    public async Task<ActionResult<ApiResponse<List<ExamConflictResponseModel>>>> CheckConflictsAsync([FromBody] ExamConflictCheckRequestModel request, CancellationToken ct)
    {
        var result = await _service.CheckConflictsAsync(request.ToServiceDto(), ct);
        var response = result.Select(x => x.ToResponseModel()).ToList();
        return Ok(ApiResponse<List<ExamConflictResponseModel>>.Ok(response, "Request processed successfully"));
    }

    [HttpGet("{id:guid}/validation")]
    public async Task<ActionResult<ApiResponse<ExamScheduleValidationResponseModel>>> ValidateScheduleAsync(Guid id, CancellationToken ct)
    {
        var result = await _service.ValidateScheduleAsync(id, ct);
        var response = result.ToResponseModel();
        return Ok(ApiResponse<ExamScheduleValidationResponseModel>.Ok(response, "Request processed successfully"));
    }
}
