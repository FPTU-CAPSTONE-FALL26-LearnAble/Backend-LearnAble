using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.Interfaces;

public interface IQuestionCopyService
{
    Task<QuestionDto> CopyAsync(Guid id, QuestionPurpose targetPurpose, CancellationToken ct);
}
