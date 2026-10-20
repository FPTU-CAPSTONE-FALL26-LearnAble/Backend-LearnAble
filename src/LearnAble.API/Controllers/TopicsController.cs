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
public class TopicsController : ControllerBase
{
    private readonly ITopicService _topicService;

    public TopicsController(ITopicService topicService)
    {
        _topicService = topicService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] TopicQueryRequestModel query)
    {
        var result = await _topicService.GetAllAsync(query.ToServiceDto());
        var mapped = result.ToResponseModel();

        if (string.IsNullOrWhiteSpace(query.Fields))
        {
            return Ok(ApiResponse<PagedResponseModel<TopicResponseModel>>.Ok(mapped));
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
    public async Task<ActionResult<ApiResponse<TopicResponseModel>>> GetById(Guid id)
    {
        var topic = await _topicService.GetByIdAsync(id);
        if (topic is null)
            return NotFound(ApiResponse<TopicResponseModel>.Fail("Topic not found"));

        return Ok(ApiResponse<TopicResponseModel>.Ok(topic.ToResponseModel()));
    }

    [Authorize(Roles = "Lecturer")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<TopicResponseModel>>> Create([FromBody] CreateTopicRequestModel request)
    {
        try
        {
            var created = await _topicService.CreateAsync(request.ToServiceDto());
            var response = ApiResponse<TopicResponseModel>.Ok(created.ToResponseModel(), "Topic created successfully");
            return CreatedAtAction(nameof(GetById), new { id = created.TopicId }, response);
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(ApiResponse<TopicResponseModel>.Fail(ex.Message));
        }
        catch (DuplicateCodeException ex)
        {
            return Conflict(ApiResponse<TopicResponseModel>.Fail(ex.Message));
        }
    }

    [Authorize(Roles = "Lecturer,Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object?>>> Update(Guid id, [FromBody] UpdateTopicRequestModel request)
    {
        var updated = await _topicService.UpdateAsync(id, request.ToServiceDto());
        if (!updated)
            return NotFound(ApiResponse<object?>.Fail("Topic not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Topic updated successfully"));
    }

    [Authorize(Roles = "Lecturer,Admin")]
    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<ApiResponse<object?>>> Deactivate(Guid id)
    {
        var deactivated = await _topicService.DeactivateAsync(id);
        if (!deactivated)
            return NotFound(ApiResponse<object?>.Fail("Topic not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Topic deactivated successfully"));
    }

    [Authorize(Roles = "Lecturer,Admin")]
    [HttpPatch("{id:guid}/activate")]
    public async Task<ActionResult<ApiResponse<object?>>> Activate(Guid id)
    {
        var activated = await _topicService.ActivateAsync(id);
        if (!activated)
            return NotFound(ApiResponse<object?>.Fail("Topic not found"));

        return Ok(ApiResponse<object?>.Ok(null, "Topic activated successfully"));
    }
}
