using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Exceptions;

public sealed class QuestionImportValidationException(QuestionImportValidationDto validation) : Exception("The workbook contains validation errors.")
{
    public QuestionImportValidationDto Validation { get; } = validation;
}
public sealed class QuestionImportConflictException(string message) : Exception(message);
public sealed class QuestionImportFileTooLargeException() : Exception("The workbook exceeds the 5 MB upload limit.");
