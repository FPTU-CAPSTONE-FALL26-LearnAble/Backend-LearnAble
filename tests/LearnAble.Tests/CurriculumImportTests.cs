using ClosedXML.Excel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.Curriculums.Import;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class CurriculumImportTests
{
    internal static MemoryStream Workbook(string code = "IMPORT-SE", string mappingCode = "IMPORT-SE", string subject = "IMPORT-SUB", bool duplicate = false)
    {
        using var wb = new XLWorkbook();
        var c = wb.AddWorksheet("Curriculums");
        c.Cell(1, 1).InsertData(new[] { new[] { "Code", "Curriculum", "Major code", "Version", "Intake year", "Effective from", "Effective to" },
            new[] { code, "Import curriculum", "IMPORT-MAJOR", "1.0", "2026", "2026-01-01", "2030-01-01" } });
        var m = wb.AddWorksheet("Subject mapping");
        m.Cell(1, 1).InsertData(new[] { new[] { "Curriculum code", "Subject code", "Suggested semester" }, new[] { mappingCode, subject, "2" } });
        if (duplicate) m.Cell(3, 1).InsertData(new[] { new[] { mappingCode, subject, "3" } });
        var output = new MemoryStream(); wb.SaveAs(output); output.Position = 0; return output;
    }

    private sealed record Access(Guid? UserId, Guid? UniversityId) : IUniversityAccessContext
    {
        public bool IsSystemAdministrator => false;
    }

    private static async Task<(LearnAbleDbContext Db, CurriculumImportService Service, AppUser Actor)> Setup(UserRole role = UserRole.Staff)
    {
        var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var university = new University { UniversityId = Guid.NewGuid(), Code = "IMPORT", NameEn = "Import test" };
        var department = new Department { UniversityId = university.UniversityId, DepartmentCode = "IMPORT-DEP", DepartmentName = "Import" };
        var major = new Major { DepartmentId = department.DepartmentId, Department = department, MajorCode = "IMPORT-MAJOR", MajorName = "Import" };
        var actor = new AppUser { UniversityId = university.UniversityId, Role = role, UserCode = "IMPORT-STAFF", FullName = "Import staff", Email = "import@example.com", PasswordHash = "unused" };
        db.AddRange(university, department, major, actor, new Subject { UniversityId = university.UniversityId, SubjectCode = "IMPORT-SUB", SubjectNameEn = "Import subject" });
        await db.SaveChangesAsync();
        return (db, new(new CurriculumImportRepository(db), new Access(actor.UserId, university.UniversityId)), actor);
    }

    [Fact]
    public async Task ValidateDoesNotWrite_ImportPersistsMappingAndSemester_RepeatIsRejected()
    {
        var (db, service, _) = await Setup(); await using var owned = db;
        using var file = Workbook();
        var preview = await service.ExecuteAsync("file.xlsx", file, false, default);
        Assert.True(preview.IsValid); Assert.Empty(await db.Curriculums.ToListAsync());
        file.Position = 0;
        var imported = await service.ExecuteAsync("file.xlsx", file, true, default);
        Assert.True(imported.IsValid); Assert.Single(imported.CreatedCurriculumIds);
        Assert.Equal(CurriculumStatus.Draft, (await db.Curriculums.SingleAsync()).Status);
        Assert.Equal((short?)2, (await db.CurriculumSubjects.SingleAsync()).SuggestedSemester);
        var academic = new StaffAcademicService(new StaffAcademicRepository(db), new Access(null, null));
        Assert.Equal((short?)2, (await academic.GetSubjectsAsync(imported.CreatedCurriculumIds[0], default)).Subjects.Single().SuggestedSemester);
        file.Position = 0;
        Assert.Contains((await service.ExecuteAsync("file.xlsx", file, true, default)).Errors, e => e.Code == "CODE_EXISTS");
        Assert.Single(await db.Curriculums.ToListAsync()); Assert.Single(await db.CurriculumSubjects.ToListAsync());
    }

    [Theory]
    [InlineData("SE20", "SE18", "IMPORT-SUB", false, "CURRICULUM_NOT_FOUND")]
    [InlineData("IMPORT-SE", "IMPORT-SE", "UNKNOWN", false, "SUBJECT_NOT_FOUND")]
    [InlineData("IMPORT-SE", "IMPORT-SE", "IMPORT-SUB", true, "DUPLICATE_MAPPING")]
    public async Task InvalidMappingRejectsEntireWorkbook(string code, string mappingCode, string subject, bool duplicate, string expected)
    {
        var (db, service, _) = await Setup(); await using var owned = db;
        using var file = Workbook(code, mappingCode, subject, duplicate);
        var result = await service.ExecuteAsync("file.xlsx", file, true, default);
        Assert.False(result.IsValid); Assert.Contains(result.Errors, e => e.Sheet == "Subject mapping" && e.Code == expected);
        Assert.Empty(await db.Curriculums.ToListAsync()); Assert.Empty(await db.CurriculumSubjects.ToListAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InactiveAndOtherUniversitySubjectsAreRejected(bool otherUniversity)
    {
        var (db, service, _) = await Setup(); await using var owned = db;
        var subject = await db.Subjects.SingleAsync();
        if (otherUniversity) subject.UniversityId = Guid.NewGuid(); else subject.IsActive = false;
        await db.SaveChangesAsync();
        using var file = Workbook();
        Assert.Contains((await service.ExecuteAsync("file.xlsx", file, true, default)).Errors, e => e.Code == "SUBJECT_NOT_FOUND");
        Assert.Empty(await db.Curriculums.ToListAsync());
    }

    [Fact]
    public async Task NonStaffCannotImport()
    {
        var (db, service, _) = await Setup(UserRole.Lecturer); await using var owned = db;
        using var file = Workbook();
        await Assert.ThrowsAsync<AccessDeniedException>(() => service.ExecuteAsync("file.xlsx", file, true, default));
    }

    [Fact]
    public async Task MissingSheetAndInvalidValuesAreReported()
    {
        using var source = Workbook(); using var wb = new XLWorkbook(source);
        wb.Worksheet("Subject mapping").Delete();
        wb.Worksheet("Curriculums").Cell("E2").Value = "bad-year";
        wb.Worksheet("Curriculums").Cell("G2").Value = "2020-01-01";
        using var file = new MemoryStream(); wb.SaveAs(file); file.Position = 0;
        var result = await CurriculumImportWorkbook.ReadAsync("file.xlsx", file, default);
        Assert.Contains(result.Errors, e => e.Code == "MISSING_SHEET");
        Assert.Contains(result.Errors, e => e.Code == "INVALID_YEAR");
        Assert.Contains(result.Errors, e => e.Code == "INVALID_DATE_RANGE");
    }

    [Fact]
    public async Task InvalidFileIsSafeError()
    {
        using var file = new MemoryStream([1, 2, 3]);
        await Assert.ThrowsAsync<InvalidRequestException>(() => CurriculumImportWorkbook.ReadAsync("file.xlsx", file, default));
    }

    [Theory]
    [InlineData("semester", "INVALID_SEMESTER")]
    [InlineData("formula", "FORMULA_NOT_ALLOWED")]
    [InlineData("header", "MISSING_COLUMN")]
    public async Task UnsupportedCellValuesAreReported(string change, string expected)
    {
        using var source = Workbook(); using var wb = new XLWorkbook(source);
        var sheet = wb.Worksheet("Subject mapping");
        if (change == "semester") sheet.Cell("C2").Value = "-1";
        if (change == "formula") sheet.Cell("C2").FormulaA1 = "1+1";
        if (change == "header") sheet.Cell("B1").Value = "Wrong header";
        using var file = new MemoryStream(); wb.SaveAs(file); file.Position = 0;
        Assert.Contains((await CurriculumImportWorkbook.ReadAsync("file.xlsx", file, default)).Errors, e => e.Code == expected);
    }

    [Fact]
    public async Task SaveFailureDisposesTransactionWithoutCommitting()
    {
        var (db, _, actor) = await Setup(); await using var owned = db;
        var repository = new Moq.Mock<LearnAble.BE.Repositories.Interfaces.ICurriculumImportRepository>();
        var transaction = new Moq.Mock<LearnAble.BE.Repositories.Interfaces.IRepositoryTransaction>();
        repository.Setup(r => r.BeginAsync(default)).ReturnsAsync(transaction.Object);
        repository.Setup(r => r.GetActorAsync(actor.UserId, default)).ReturnsAsync(actor);
        repository.Setup(r => r.GetMajorsAsync(actor.UniversityId!.Value, default)).ReturnsAsync(await db.Majors.Include(m => m.Department).ToListAsync());
        repository.Setup(r => r.GetSubjectsAsync(actor.UniversityId!.Value, default)).ReturnsAsync(await db.Subjects.ToListAsync());
        repository.Setup(r => r.ExistingCodesAsync(Moq.It.IsAny<string[]>(), default)).ReturnsAsync([]);
        repository.Setup(r => r.SaveAsync(Moq.It.IsAny<IReadOnlyList<Curriculum>>(), Moq.It.IsAny<IReadOnlyList<CurriculumSubject>>(), Moq.It.IsAny<AuditLog>(), default))
            .ThrowsAsync(new LearnAble.BE.Repositories.Exceptions.RepositoryException(LearnAble.BE.Repositories.Exceptions.PersistenceFailure.ForeignKey));
        var service = new CurriculumImportService(repository.Object, new Access(actor.UserId, actor.UniversityId));
        using var file = Workbook();
        await Assert.ThrowsAsync<StaffManagementException>(() => service.ExecuteAsync("file.xlsx", file, true, default));
        transaction.Verify(t => t.CommitAsync(Moq.It.IsAny<CancellationToken>()), Moq.Times.Never);
        transaction.Verify(t => t.DisposeAsync(), Moq.Times.Once);
    }
}
