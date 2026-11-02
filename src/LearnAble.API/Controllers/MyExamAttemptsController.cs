using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;
[ApiController]
[ApiVersion("1.0")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = "Student")]
[Route("api/v{version:apiVersion}/me/exam-schedules")]
[StableErrorCodes]
public sealed class MyExamAttemptsController : ControllerBase
{
    private readonly IExamAttemptService _service;
    public MyExamAttemptsController(IExamAttemptService service)
    {
        _service = service;
    }

    private Guid StudentId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Starts the student's only attempt for this schedule, or returns the existing one.</summary>
    [HttpPost("{scheduleId:guid}/attempt")]
    public async Task<ActionResult<ApiResponse<ExamAttemptSessionResponseModel>>> Start(Guid scheduleId, CancellationToken cancellationToken)
    {
        var result = await _service.StartAsync(scheduleId, StudentId, cancellationToken);
        var response = result.Session.ToResponseModel();
        if (!result.Created)
        {
            return Ok(ApiResponse<ExamAttemptSessionResponseModel>.Ok(response, "Attempt retrieved"));
        }

        return CreatedAtAction(
            nameof(ExamAttemptsController.Get),
            "ExamAttempts",
            new { attemptId = response.AttemptId, version = "1" },
            ApiResponse<ExamAttemptSessionResponseModel>.Ok(response, "Attempt started")
        );
    }

    /// <summary>Locates the existing attempt without creating one.</summary>
    [HttpGet("{scheduleId:guid}/attempt")]
    public async Task<ActionResult<ApiResponse<ExamAttemptSessionResponseModel>>> Get(Guid scheduleId, CancellationToken cancellationToken)
    {
        var result = await _service.GetByScheduleAsync(scheduleId, StudentId, cancellationToken);
        return Ok(ApiResponse<ExamAttemptSessionResponseModel>.Ok(result.ToResponseModel(), "Attempt retrieved"));
    }
}
