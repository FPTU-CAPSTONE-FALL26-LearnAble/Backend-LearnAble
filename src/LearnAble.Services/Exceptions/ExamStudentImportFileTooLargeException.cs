namespace LearnAble.BE.Services.Exceptions;

public sealed class ExamStudentImportFileTooLargeException : Exception
{
    public ExamStudentImportFileTooLargeException() : base("The student workbook must not exceed 5 MB.") { }
}
