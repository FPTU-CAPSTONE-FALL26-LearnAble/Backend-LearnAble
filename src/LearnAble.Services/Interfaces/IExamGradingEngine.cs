using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.Interfaces;

public interface IExamGradingEngine
{
    string Version { get; }
    decimal? Grade(FrozenQuestion question, decimal maxScore, AnswerPayloadDto? answer, ExamScoringPolicy policy);
}
