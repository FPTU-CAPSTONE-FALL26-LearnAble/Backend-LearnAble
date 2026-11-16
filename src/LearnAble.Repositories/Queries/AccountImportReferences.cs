namespace LearnAble.BE.Repositories.Queries;

public sealed record ImportMajor(Guid Id, string Code);
public sealed record ImportCurriculum(Guid Id, string Code, Guid MajorId, int IntakeYear);
public sealed record ImportDepartment(Guid Id, string Code);
public sealed record AccountImportReferences(List<ImportMajor> Majors, List<ImportCurriculum> Curricula,
    List<ImportDepartment> Departments);
public sealed record AccountImportConflicts(List<string> Codes, List<string> Emails);
