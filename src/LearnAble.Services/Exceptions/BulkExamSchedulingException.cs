using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Exceptions;

public sealed class BulkExamSchedulingException(string code, string message, BulkExamSchedulePlanDto? plan = null) : Exception(message)
{
    public string Code { get; } = code;
    public BulkExamSchedulePlanDto? Plan { get; } = plan;
}
