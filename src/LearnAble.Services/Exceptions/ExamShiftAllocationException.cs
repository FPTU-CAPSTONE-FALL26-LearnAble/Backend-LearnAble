using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Exceptions;

public sealed class ExamShiftAllocationException(string code, string message, ExamShiftAllocationPlanDto? plan = null) : Exception(message)
{
    public string Code { get; } = code;
    public ExamShiftAllocationPlanDto? Plan { get; } = plan;
}
