using LearnAble.BE.Services.Materials;
using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;
[Authorize]
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public class LearningMaterialsController : ControllerBase
{
    private readonly ILearningMaterialService _materialService;
    public LearningMaterialsController(ILearningMaterialService materialService)
    {
        _materialService = materialService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] LearningMaterialQueryRequestModel query)
    {
        var result = await _materialService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();
        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<LearningMaterialResponseModel>>.Ok(mapped));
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
    public async Task<ActionResult<ApiResponse<LearningMaterialResponseModel>>> GetById(Guid id)
    {
        var material = await _materialService.GetByIdAsync(id);
        if (material is null)
        {
            return NotFound(ApiResponse<LearningMaterialResponseModel>.Fail("Learning material not found"));
        }

        return Ok(ApiResponse<LearningMaterialResponseModel>.Ok(material.ToResponseModel()));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(DocumentUpload.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = DocumentUpload.MaxRequestBytes)]
    public async Task<ActionResult<ApiResponse<LearningMaterialResponseModel>>> Create([FromForm] CreateLearningMaterialRequestModel request, CancellationToken ct)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var roleClaim = User.FindFirstValue(ClaimTypes.Role);
        if (userIdClaim is null || !Guid.TryParse(userIdClaim, out var userId) || roleClaim is null || !Enum.TryParse<UserRole>(roleClaim, out var role))
        {
            return Unauthorized(ApiResponse<LearningMaterialResponseModel>.Fail("Invalid token"));
        }

        await using var stream = request.File.OpenReadStream();
        var created = await _materialService.CreateAsync(request.ToServiceDto(userId, role), request.File.FileName, stream, ct);
        var response = ApiResponse<LearningMaterialResponseModel>.Ok(created.ToResponseModel(), "Learning material created successfully");
        return CreatedAtAction(nameof(GetById), new { id = created.MaterialId, version = "1" }, response);
    }

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> GetFile(Guid id, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(ApiResponse<MaterialFileLinkResponseModel>.Ok((await _materialService.GetFileAsync(id, ct)).ToResponseModel()));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPut("{id:guid}/file")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(DocumentUpload.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = DocumentUpload.MaxRequestBytes)]
    public async Task<IActionResult> ReplaceFile(Guid id, [FromForm] MaterialFileUploadRequest request, CancellationToken ct)
    {
        await using var stream = request.File.OpenReadStream();
        var result = await _materialService.ReplaceFileAsync(id, request.File.FileName, stream, ct);
        var response = ApiResponse<LearningMaterialResponseModel>.Ok(result.Material.ToResponseModel(), "Material file saved successfully");
        return result.Created ? CreatedAtAction(nameof(GetFile), new { id, version = "1" }, response) : Ok(response);
    }

    [Authorize(Roles = "Lecturer")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (!await _materialService.DeleteAsync(id, ct))
        {
            return NotFound(ApiResponse<object?>.Fail("Learning material not found"));
        }

        return Ok(ApiResponse<object?>.Ok(null, "Learning material deleted successfully"));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateLearningMaterialRequestModel request)
    {
        var updated = await _materialService.UpdateAsync(id, request.ToServiceDto());
        if (!updated)
        {
            return NotFound(ApiResponse<object?>.Fail("Learning material not found"));
        }

        return Ok(ApiResponse<object?>.Ok(null, "Learning material updated successfully"));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPost("{id:guid}/index")]
    public async Task<IActionResult> Index(Guid id, [FromServices] ILearningMaterialIndexService indexer, CancellationToken ct)
    {
        await indexer.IndexAsync(id, ct);
        var material = await _materialService.GetByIdAsync(id) ?? throw new EntityNotFoundException("Learning material", id);
        return Ok(ApiResponse<LearningMaterialResponseModel>.Ok(material.ToResponseModel(), "Document indexed successfully"));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPatch("{id:guid}/publish")]
    public async Task<ActionResult<ApiResponse<object?>>> Publish(Guid id)
    {
        var published = await _materialService.PublishAsync(id);
        if (!published)
        {
            return NotFound(ApiResponse<object?>.Fail("Learning material not found"));
        }

        return Ok(ApiResponse<object?>.Ok(null, "Learning material published successfully"));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPatch("{id:guid}/archive")]
    public async Task<ActionResult<ApiResponse<object?>>> Archive(Guid id)
    {
        var archived = await _materialService.ArchiveAsync(id);
        if (!archived)
        {
            return NotFound(ApiResponse<object?>.Fail("Learning material not found"));
        }

        return Ok(ApiResponse<object?>.Ok(null, "Learning material archived successfully"));
    }
}
