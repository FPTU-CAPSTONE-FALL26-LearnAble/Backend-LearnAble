namespace LearnAble.BE.Repositories.Exceptions;
public sealed class ExamReportLimitException() : Exception("Report exceeds the configured row limit. Narrow the report filters.");
