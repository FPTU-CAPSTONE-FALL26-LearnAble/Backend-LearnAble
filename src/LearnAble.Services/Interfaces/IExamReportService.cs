using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.Services.Interfaces;

public interface IExamReportService
{
    Task<ExamReportOverviewDto> OverviewAsync(Guid examSubjectId, ExamReportFilter filter, CancellationToken token);
    Task<ExamReportStudentsDto> StudentsAsync(Guid examSubjectId, ExamReportFilter filter, CancellationToken token);
    Task<ExamReportIncidentsDto> IncidentsAsync(Guid examSubjectId, ExamReportFilter filter, CancellationToken token);
    Task<ExamReportFile> ExportAsync(Guid examSubjectId, ExamReportFilter filter, string format, string section, CancellationToken token);
}
public interface IExamReportFileWriter
{
    ExamReportFile Create(ExamReportDocument document, string format, string section);
}
