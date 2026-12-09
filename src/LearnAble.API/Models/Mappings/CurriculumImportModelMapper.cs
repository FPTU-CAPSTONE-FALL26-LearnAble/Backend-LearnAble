using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class CurriculumImportModelMapper
{
    public static CurriculumImportResponseModel ToResponseModel(this CurriculumImportResult d) => new(d.IsValid, d.CurriculumCount, d.MappingCount,
        d.Curriculums.Select(c => new CurriculumImportRowResponseModel(c.Row, c.Code, c.Name, c.MajorCode, c.Version, c.IntakeYear, c.EffectiveFrom, c.EffectiveTo)).ToList(),
        d.Mappings.Select(m => new CurriculumImportMappingResponseModel(m.Row, m.CurriculumCode, m.SubjectCode, m.SuggestedSemester)).ToList(),
        d.Errors.Select(e => new CurriculumImportErrorResponseModel(e.Sheet, e.Row, e.Column, e.Code, e.Message)).ToList(), d.CreatedCurriculumIds);
}
