using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace LearnAble.BE.API.Controllers;
[ApiController]
[ApiVersion("1.0")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = "Lecturer")]
[Route("api/v{version:apiVersion}/lecturer/exam-schedules")]
public sealed class LecturerExamSchedulesController : ControllerBase
{
    private readonly IExamRoomOperationService _service;
    public LecturerExamSchedulesController(IExamRoomOperationService service)
    {
        _service = service;
    }

    private Guid LecturerId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("{scheduleId:guid}/students")]
    public async Task<ActionResult<ApiResponse<PagedResponseModel<ExamRoomStudentResponseModel>>>> GetStudents(Guid scheduleId, [FromQuery] ExamRoomStudentQueryRequestModel query, CancellationToken cancellationToken)
    {
        var result = await _service.GetStudentsAsync(scheduleId, LecturerId, query.ToServiceDto(), cancellationToken);
        return Ok(ApiResponse<PagedResponseModel<ExamRoomStudentResponseModel>>.Ok(result.ToSchedulingResponse(x => x.ToResponseModel())));
    }

    [HttpGet("{scheduleId:guid}/seat-map")]
    public async Task<ActionResult<ApiResponse<ExamSeatMapResponseModel>>> GetSeatMap(Guid scheduleId, CancellationToken cancellationToken)
    {
        var result = await _service.GetSeatMapAsync(scheduleId, LecturerId, cancellationToken);
        return Ok(ApiResponse<ExamSeatMapResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPut("{scheduleId:guid}/enrollments/{enrollmentId:guid}/check-in")]
    public async Task<ActionResult<ApiResponse<ExamAttendanceResponseModel>>> CheckIn(Guid scheduleId, Guid enrollmentId, CancellationToken cancellationToken)
    {
        var result = await _service.CheckInAsync(scheduleId, enrollmentId, LecturerId, cancellationToken);
        return Ok(ApiResponse<ExamAttendanceResponseModel>.Ok(result.ToResponseModel(), "Student checked in successfully"));
    }

    [HttpDelete("{scheduleId:guid}/enrollments/{enrollmentId:guid}/check-in")]
    public async Task<ActionResult<ApiResponse<ExamAttendanceResponseModel>>> UndoCheckIn(Guid scheduleId, Guid enrollmentId, CancellationToken cancellationToken)
    {
        var result = await _service.UndoCheckInAsync(scheduleId, enrollmentId, LecturerId, cancellationToken);
        return Ok(ApiResponse<ExamAttendanceResponseModel>.Ok(result.ToResponseModel(), "Student check-in undone successfully"));
    }

    [HttpPut("{scheduleId:guid}/enrollments/{enrollmentId:guid}/absence")]
    [StableErrorCodes]
    public async Task<ActionResult<ApiResponse<ExamAttendanceResponseModel>>> MarkAbsent(
        Guid scheduleId,
        Guid enrollmentId,
        [FromBody] ExamAbsenceRequestModel request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        var revision = ETagHelper.ParseIfMatch(ifMatch, enrollmentId);
        var result = await _service.MarkAbsentAsync(scheduleId, enrollmentId, LecturerId, revision, request.ToServiceDto(), cancellationToken);
        Response.Headers.ETag = ETagHelper.Create(enrollmentId, result.AttendanceRevision);
        return Ok(ApiResponse<ExamAttendanceResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPost("{scheduleId:guid}/enrollments/{enrollmentId:guid}/absence/undo")]
    [StableErrorCodes]
    public async Task<ActionResult<ApiResponse<ExamAttendanceResponseModel>>> UndoAbsence(
        Guid scheduleId,
        Guid enrollmentId,
        [FromBody] ExamAbsenceRequestModel request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        var revision = ETagHelper.ParseIfMatch(ifMatch, enrollmentId);
        var result = await _service.UndoAbsenceAsync(scheduleId, enrollmentId, LecturerId, revision, request.ToServiceDto(), cancellationToken);
        Response.Headers.ETag = ETagHelper.Create(enrollmentId, result.AttendanceRevision);
        return Ok(ApiResponse<ExamAttendanceResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPost("{scheduleId:guid}/close")]
    [StableErrorCodes]
    public async Task<ActionResult<ApiResponse<ExamRoomCloseResponseModel>>> Close(Guid scheduleId, CancellationToken cancellationToken)
    {
        var result = await _service.CloseAsync(scheduleId, LecturerId, cancellationToken);
        return Ok(ApiResponse<ExamRoomCloseResponseModel>.Ok(result.ToResponseModel(), "Exam room closed successfully"));
    }

    [HttpPost("{scheduleId:guid}/open")]
    [StableErrorCodes]
    public async Task<ActionResult<ApiResponse<ExamRoomOpenResponseModel>>> Open(
        Guid scheduleId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] OpenExamRoomRequestModel? request,
        CancellationToken cancellationToken)
    {
        // The paper is required on first opening; an empty body stays valid for retries of an already open room.
        var result = await _service.OpenAsync(scheduleId, LecturerId, request?.ExamPaperId, cancellationToken);
        return Ok(ApiResponse<ExamRoomOpenResponseModel>.Ok(result.ToResponseModel(), "Exam room opened successfully"));
    }

    [HttpPut("{scheduleId:guid}/enrollments/{enrollmentId:guid}/check-out")]
    public async Task<ActionResult<ApiResponse<ExamAttendanceResponseModel>>> CheckOut(Guid scheduleId, Guid enrollmentId, CancellationToken cancellationToken)
    {
        var result = await _service.CheckOutAsync(scheduleId, enrollmentId, LecturerId, cancellationToken);
        return Ok(ApiResponse<ExamAttendanceResponseModel>.Ok(result.ToResponseModel(), "Student checked out successfully"));
    }
}
