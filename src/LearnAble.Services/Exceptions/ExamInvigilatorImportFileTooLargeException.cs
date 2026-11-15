namespace LearnAble.BE.Services.Exceptions;

public sealed class ExamInvigilatorImportFileTooLargeException() : Exception("The invigilator workbook exceeds the 5 MB limit.");
