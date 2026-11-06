using System.Text.Json.Serialization;
using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class InvigilationPeriodRequestModel
{
    public Guid SemesterId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public DateOnly ExamFromDate { get; set; }
    public DateOnly ExamToDate { get; set; }
    public DateTimeOffset RegistrationOpensAt { get; set; }
    public DateTimeOffset RegistrationClosesAt { get; set; }
}
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class InvigilationSlotRequestModel
{
    public string Name { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
}
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class InvigilationSlotBatchRequestModel { public List<InvigilationSlotRequestModel> Slots { get; set; } = []; }
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class LecturerAvailabilityRequestModel { public List<Guid> SlotIds { get; set; } = []; }
public sealed class InvigilationQueryRequestModel
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public Guid? SemesterId { get; set; }
    public InvigilationPeriodStatus? Status { get; set; }
    public Guid? SlotId { get; set; }
    public Guid? LecturerId { get; set; }
    public string? Search { get; set; }
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
}
