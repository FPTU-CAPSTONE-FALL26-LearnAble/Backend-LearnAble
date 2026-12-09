namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record CurriculumImportErrorResponseModel(string Sheet, int Row, string Column, string Code, string Message);
public sealed record CurriculumImportRowResponseModel(int Row, string Code, string Name, string MajorCode, string Version,
    short IntakeYear, DateOnly? EffectiveFrom, DateOnly? EffectiveTo);
public sealed record CurriculumImportMappingResponseModel(int Row, string CurriculumCode, string SubjectCode, short? SuggestedSemester);
public sealed record CurriculumImportResponseModel(bool IsValid, int CurriculumCount, int MappingCount,
    IReadOnlyList<CurriculumImportRowResponseModel> Curriculums, IReadOnlyList<CurriculumImportMappingResponseModel> Mappings,
    IReadOnlyList<CurriculumImportErrorResponseModel> Errors, IReadOnlyList<Guid> CreatedCurriculumIds);
