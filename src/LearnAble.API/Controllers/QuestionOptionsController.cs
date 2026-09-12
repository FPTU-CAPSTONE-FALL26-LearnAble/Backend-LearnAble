using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace LearnAble.BE.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public class QuestionOptionsController : ControllerBase
{
    private readonly IQuestionOptionService _questionOptionService;

    public QuestionOptionsController(IQuestionOptionService questionOptionService)
    {
        _questionOptionService = questionOptionService;
    }

    // GET /api/v1/questionoptions?questionId=...&isCorrect=true&sortBy=displayOrder&fields=optionId,content&pageNumber=1&pageSize=10
    // Note: deleting a Question cascades to its options (FK OnDelete.Cascade).
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] QuestionOptionQueryRequestModel query)
    {
        var result = await _questionOptionService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<QuestionOptionResponseModel>>.Ok(mapped));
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
    public async Task<ActionResult<ApiResponse<QuestionOptionResponseModel>>> GetById(Guid id)
    {
        var option = await _questionOptionService.GetByIdAsync(id);
        if (option is null)
            return NotFound(ApiResponse<QuestionOptionResponseModel>.Fail("Question option not found"));

        return Ok(ApiResponse<QuestionOptionResponseModel>.Ok(option.ToResponseModel()));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<QuestionOptionResponseModel>>> Create([FromBody] CreateQuestionOptionRequestModel request)
    {
        try
        {
            var created = await _questionOptionService.CreateAsync(request.ToServiceDto());
            var response = ApiResponse<QuestionOptionResponseModel>.Ok(created.ToResponseModel(), "Question option created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.OptionId }, response);
        }
        catch (QuestionNotFoundException ex)
        {
            return NotFound(ApiResponse<QuestionOptionResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateDisplayOrderException ex)
        {
            return Conflict(ApiResponse<QuestionOptionResponseModel>.Fail(ex.Message));
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateQuestionOptionRequestModel request)
    {
        try
        {
            var updated = await _questionOptionService.UpdateAsync(id, request.ToServiceDto());
            if (!updated)
                return NotFound(ApiResponse<object?>.Fail("Question option not found"));

            return Ok(ApiResponse<object?>.Ok(null, "Question option updated successfully"));
        }
        catch (DuplicateDisplayOrderException ex)
        {
            return Conflict(ApiResponse<object?>.Fail(ex.Message));
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Delete(Guid id)
    {
        var deleted = await _questionOptionService.DeleteAsync(id);
        if (!deleted)
            return NotFound(ApiResponse<object?>.Fail("Question option not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Question option deleted successfully"));
    }
}
