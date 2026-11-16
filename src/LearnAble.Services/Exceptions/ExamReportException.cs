namespace LearnAble.BE.Services.Exceptions;
public enum ExamReportError { InvalidRequest, Forbidden, NotFound, TooLarge }
public sealed class ExamReportException(ExamReportError error, string code, string message) : Exception(message)
{
    public ExamReportError Error { get; } = error;
    public string Code { get; } = code;
}
