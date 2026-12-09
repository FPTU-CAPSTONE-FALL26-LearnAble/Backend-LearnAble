namespace LearnAble.BE.Services.DTOs;

public sealed record CurriculumImportError(string Sheet, int Row, string Column, string Code, string Message);
public sealed record CurriculumImportRow(int Row, string Code, string Name, string MajorCode, string Version,
    short IntakeYear, DateOnly? EffectiveFrom, DateOnly? EffectiveTo);
public sealed record CurriculumImportMapping(int Row, string CurriculumCode, string SubjectCode, short? SuggestedSemester);
public sealed record CurriculumImportResult(bool IsValid, int CurriculumCount, int MappingCount,
    IReadOnlyList<CurriculumImportRow> Curriculums, IReadOnlyList<CurriculumImportMapping> Mappings,
    IReadOnlyList<CurriculumImportError> Errors, IReadOnlyList<Guid> CreatedCurriculumIds);
