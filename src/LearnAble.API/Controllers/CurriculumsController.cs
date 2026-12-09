using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[Authorize]
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public class CurriculumsController : ControllerBase
{
    [Authorize(Roles = "Staff")]
    [HttpPost("import/validate")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LearnAble.BE.Services.Curriculums.Import.CurriculumImportWorkbook.MaximumRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = LearnAble.BE.Services.Curriculums.Import.CurriculumImportWorkbook.MaximumRequestBytes)]
    public async Task<IActionResult> ValidateImport([FromForm] CurriculumImportRequestModel request, CancellationToken ct)
    {
        await using var stream = request.File.OpenReadStream();
        var result = await _importService.ExecuteAsync(request.File.FileName, stream, false, ct);
        return Ok(ApiResponse<CurriculumImportResponseModel>.Ok(result.ToResponseModel(), "Workbook validation completed"));
    }

    [Authorize(Roles = "Staff")]
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LearnAble.BE.Services.Curriculums.Import.CurriculumImportWorkbook.MaximumRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = LearnAble.BE.Services.Curriculums.Import.CurriculumImportWorkbook.MaximumRequestBytes)]
    public async Task<IActionResult> Import([FromForm] CurriculumImportRequestModel request, CancellationToken ct)
    {
        await using var stream = request.File.OpenReadStream();
        var result = await _importService.ExecuteAsync(request.File.FileName, stream, true, ct);
        var response = result.ToResponseModel();
        return result.IsValid ? StatusCode(StatusCodes.Status201Created, ApiResponse<CurriculumImportResponseModel>.Ok(response, "Curriculums and subjects imported as Draft"))
            : BadRequest(new ApiResponse<CurriculumImportResponseModel> { Success = false, Message = "Workbook validation failed", Data = response });
    }

    private readonly ICurriculumService _curriculumService;

    private readonly IStaffAcademicService _academicService;
    private readonly ICurriculumImportService _importService;

    public CurriculumsController(ICurriculumService curriculumService, IStaffAcademicService academicService, ICurriculumImportService importService)
    {
        _curriculumService = curriculumService;
        _academicService = academicService;
        _importService = importService;
    }

    // GET /api/v1/curriculums?searchTerm=SE&majorId=...&status=Active&intakeYear=2021&fields=curriculumId,curriculumCode&pageNumber=1&pageSize=10
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] CurriculumQueryRequestModel query)
    {
        var result = await _curriculumService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();
        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<CurriculumResponseModel>>.Ok(mapped));
        }

        var requestedFields = query.Fields.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var shapedItems = mapped.Items.Select(item => FieldSelector.Select(item, requestedFields)).ToList();
        var shapedResponse = new
        {
            items = shapedItems,
            mapped.PageNumber,
            mapped.PageSize,
            mapped.TotalCount,
            mapped.TotalPages,
            mapped.HasPreviousPage,
            mapped.HasNextPage
        };
        return Ok(ApiResponse<object>.Ok(shapedResponse));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<CurriculumResponseModel>>> GetById(Guid id)
    {
        var curriculum = await _curriculumService.GetByIdAsync(id);
        if (curriculum is null)
        {
            return NotFound(ApiResponse<CurriculumResponseModel>.Fail("Curriculum not found"));
        }

        return Ok(ApiResponse<CurriculumResponseModel>.Ok(curriculum.ToResponseModel()));
    }

    [Authorize(Roles = "Staff")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<CurriculumResponseModel>>> Create([FromBody] CreateCurriculumRequestModel request)
    {
        var created = await _curriculumService.CreateAsync(request.ToServiceDto());
        var response = ApiResponse<CurriculumResponseModel>.Ok(created.ToResponseModel(), "Curriculum created successfully");
        return CreatedAtAction(nameof(GetById), new { id = created.CurriculumId }, response);
    }

    [Authorize(Roles = "Staff")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateCurriculumRequestModel request)
    {
        var updated = await _curriculumService.UpdateAsync(id, request.ToServiceDto());
        if (!updated)
        {
            return NotFound(ApiResponse<object?>.Fail("Curriculum not found"));
        }

        return Ok(ApiResponse<object?>.Ok(null, "Curriculum updated successfully"));
    }

    [Authorize(Roles = "Staff")]
    [HttpPatch("{id:guid}/archive")]
    public async Task<ActionResult<ApiResponse<object?>>> Archive(Guid id)
    {
        var archived = await _curriculumService.ArchiveAsync(id);
        if (!archived)
        {
            return NotFound(ApiResponse<object?>.Fail("Curriculum not found"));
        }

        return Ok(ApiResponse<object?>.Ok(null, "Curriculum archived successfully"));
    }

    // Approving sets the curriculum Active and records who signed it off,
    // taken from the token rather than the request body.
    [Authorize(Roles = "Staff")]
    [HttpPatch("{id:guid}/approve")]
    public async Task<ActionResult<ApiResponse<object?>>> Approve(Guid id)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userIdClaim is null || !Guid.TryParse(userIdClaim, out var approvedBy))
        {
            return Unauthorized(ApiResponse<object?>.Fail("Invalid token"));
        }

        var approved = await _curriculumService.ApproveAsync(id, approvedBy);
        if (!approved)
        {
            return NotFound(ApiResponse<object?>.Fail("Curriculum not found"));
        }

        return Ok(ApiResponse<object?>.Ok(null, "Curriculum approved successfully"));
    }
    [HttpGet("{id:guid}/subjects")]
    public async Task<IActionResult> GetSubjects(Guid id, CancellationToken ct)
    {
        var result = await _academicService.GetSubjectsAsync(id, ct);
        Response.Headers.ETag = StaffManagementETagHelper.Create(id, result.Revision);
        return Ok(ApiResponse<CurriculumSubjectsResponseModel>.Ok(result.ToResponseModel()));
    }

    [HttpPut("{id:guid}/subjects")]
    [Authorize(Roles = "Staff")]
    public async Task<IActionResult> SetSubjects(Guid id, SetCurriculumSubjectsRequestModel request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var result = await _academicService.SetSubjectsAsync(id, request.ToServiceDto(), StaffManagementETagHelper.Parse(ifMatch, id), ct);
        Response.Headers.ETag = StaffManagementETagHelper.Create(id, result.Revision);
        return Ok(ApiResponse<CurriculumSubjectsResponseModel>.Ok(result.ToResponseModel(), "Curriculum subjects updated successfully"));
    }

}
