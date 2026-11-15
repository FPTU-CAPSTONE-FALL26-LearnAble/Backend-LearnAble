using ClosedXML.Excel;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Exams.Import;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamInvigilatorImportWorkbookTests
{
    private readonly ExamInvigilatorImportWorkbook _parser = new();

    private byte[] Workbook(Action<IXLWorksheet> populate)
    {
        using var input = new MemoryStream(_parser.CreateTemplate().Content);
        using var workbook = new XLWorkbook(input);
        populate(workbook.Worksheet(ExamInvigilatorImportWorkbook.SheetName));
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }

    [Fact]
    public async Task Text_Codes_Preserve_Leading_Zeroes_And_Numeric_Codes_Are_Rejected()
    {
        var bytes = Workbook(sheet =>
        {
            sheet.Cell(2, 1).Value = " 00123 ";
            sheet.Cell(3, 1).Value = 123;
        });
        var document = await _parser.ReadAsync("invigilators.xlsx", new MemoryStream(bytes), default);
        Assert.Equal("00123", document.Rows[0].LecturerCode);
        Assert.Empty(document.Rows[0].Errors);
        Assert.Contains(document.Rows[1].Errors, issue => issue.Code == "INVALID_LECTURER_CODE");
    }

    [Fact]
    public async Task Formula_And_External_Link_Content_Is_Rejected()
    {
        var formula = Workbook(sheet => sheet.Cell(2, 1).FormulaA1 = "1+1");
        await Assert.ThrowsAsync<InvalidRequestException>(() => _parser.ReadAsync("invigilators.xlsx", new MemoryStream(formula), default));
        var external = Workbook(sheet =>
        {
            sheet.Cell(2, 1).Value = "L123";
            sheet.Cell(2, 1).SetHyperlink(new XLHyperlink("https://example.com"));
        });
        await Assert.ThrowsAsync<InvalidRequestException>(() => _parser.ReadAsync("invigilators.xlsx", new MemoryStream(external), default));
    }

    [Fact]
    public async Task Row_And_File_Size_Limits_Are_Enforced()
    {
        var oversizedRows = Workbook(sheet =>
        {
            for (var row = 2; row <= ExamInvigilatorImportWorkbook.MaximumRows + 2; row++)
            {
                sheet.Cell(row, 1).Value = $"L{row}";
            }
        });
        await Assert.ThrowsAsync<InvalidRequestException>(() => _parser.ReadAsync("invigilators.xlsx", new MemoryStream(oversizedRows), default));
        var oversizedFile = new byte[ExamInvigilatorImportWorkbook.MaximumFileBytes + 1];
        await Assert.ThrowsAsync<ExamInvigilatorImportFileTooLargeException>(() => _parser.ReadAsync("invigilators.xlsx", new MemoryStream(oversizedFile), default));
    }

    [Fact]
    public async Task Wrong_Layout_And_Empty_Template_Cannot_Continue()
    {
        var wrongHeader = Workbook(sheet => sheet.Cell(1, 1).Value = "Name");
        var invalid = await _parser.ReadAsync("invigilators.xlsx", new MemoryStream(wrongHeader), default);
        Assert.Contains(invalid.Errors, issue => issue.Code == "INVALID_LAYOUT");
        var empty = await _parser.ReadAsync("invigilators.xlsx", new MemoryStream(_parser.CreateTemplate().Content), default);
        Assert.Contains(empty.Errors, issue => issue.Code == "NO_LECTURERS");
        await Assert.ThrowsAsync<InvalidRequestException>(() => _parser.ReadAsync("invigilators.xlsm", new MemoryStream(), default));
    }
}
