using System.Security.Claims;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public class QuestionsController : ControllerBase
{
    private readonly IQuestionService _questionService;

    public QuestionsController(IQuestionService questionService)
    {
        _questionService = questionService;
    }

    // GET /api/v1/questions?searchTerm=oop&topicId=...&difficulty=Medium&sortBy=-createdAt&fields=questionId,content&pageNumber=1&pageSize=10
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] QuestionQueryRequestModel query)
    {
        var result = await _questionService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<QuestionResponseModel>>.Ok(mapped));
        }

        var requestedFields = query.Fields.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var shapedItems = mapped.Items
            .Select(item => FieldSelector.Select(item, requestedFields))
            .ToList();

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
    public async Task<ActionResult<ApiResponse<QuestionResponseModel>>> GetById(Guid id)
    {
        var question = await _questionService.GetByIdAsync(id);
        if (question is null)
            return NotFound(ApiResponse<QuestionResponseModel>.Fail("Question not found"));

        return Ok(ApiResponse<QuestionResponseModel>.Ok(question.ToResponseModel()));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<QuestionResponseModel>>> Create([FromBody] CreateQuestionRequestModel request)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var roleClaim = User.FindFirstValue(ClaimTypes.Role);

        if (userIdClaim is null || !Guid.TryParse(userIdClaim, out var userId)
            || roleClaim is null || !Enum.TryParse<UserRole>(roleClaim, out var role))
        {
            return Unauthorized(ApiResponse<QuestionResponseModel>.Fail("Invalid token"));
        }

        try
        {
            var created = await _questionService.CreateAsync(request.ToServiceDto(userId, role));
            var response = ApiResponse<QuestionResponseModel>.Ok(created.ToResponseModel(), "Question created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.QuestionId }, response);
        }
        catch (TopicNotFoundException ex)
        {
            return NotFound(ApiResponse<QuestionResponseModel>.Fail(ex.Message));
        }
        catch (InvalidQuestionCreatorException ex)
        {
            return Unauthorized(ApiResponse<QuestionResponseModel>.Fail(ex.Message));
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateQuestionRequestModel request)
    {
        var updated = await _questionService.UpdateAsync(id, request.ToServiceDto());
        if (!updated)
            return NotFound(ApiResponse<object?>.Fail("Question not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Question updated successfully"));
    }

    [HttpPatch("{id:guid}/archive")]
    public async Task<ActionResult<ApiResponse<object?>>> Archive(Guid id)
    {
        var archived = await _questionService.ArchiveAsync(id);
        if (!archived)
            return NotFound(ApiResponse<object?>.Fail("Question not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Question archived successfully"));
    }
}
