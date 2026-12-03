using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;
using LearnAble.BE.Services.Exams.Import;
using LearnAble.BE.Services.Exceptions;
using Xunit;
using Microsoft.Extensions.Logging;

namespace LearnAble.BE.Tests;

public sealed class ExamStudentImportWorkbookTests
{
    private sealed class CaptureLogger : ILogger<ExamStudentImportWorkbook>
    {
        public List<string> Messages { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }

    [Fact]
    public async Task Parser_failures_log_stage_and_exception_type_without_file_or_cell_values()
    {
        var logger = new CaptureLogger();
        var codec = new ExamStudentImportWorkbook(logger);
        const string privateFileName = "private-student-SE123456.xlsx";
        var error = await Assert.ThrowsAsync<InvalidRequestException>(() => codec.ReadAsync(privateFileName,
            new MemoryStream(Encoding.UTF8.GetBytes("private-cell-value")), CancellationToken.None));
        Assert.Equal("The workbook is invalid or contains unsupported content. Download a new template.", error.Message);
        var message = Assert.Single(logger.Messages);
        Assert.Contains("archive-inspection", message);
        Assert.Contains("ExceptionType=", message);
        Assert.DoesNotContain(privateFileName, message);
        Assert.DoesNotContain("private-cell-value", message);
    }

    internal static byte[] Fill(byte[] template, Action<IXLWorksheet> populate)
    {
        using var input = new MemoryStream(template);
        using var workbook = new XLWorkbook(input);
        populate(workbook.Worksheet("Students"));
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }

    [Fact]
    public async Task Template_Has_Blank_Text_Code_Sheet_English_Examples_And_Ten_Thousand_Row_Limit()
    {
        var codec = new ExamStudentImportWorkbook();
        var template = codec.CreateTemplate();
        using var stream = new MemoryStream(template.Content);
        using var workbook = new XLWorkbook(stream);
        var students = workbook.Worksheet("Students");
        Assert.Equal(1, students.LastRowUsed(XLCellsUsedOptions.Contents)!.RowNumber());
        Assert.Equal("@", students.Column(1).Style.NumberFormat.Format);
        Assert.Equal(3, students.LastColumnUsed(XLCellsUsedOptions.Contents)!.ColumnNumber());
        Assert.Contains("10,000", workbook.Worksheet("Instructions").Cell(4, 1).GetString());
        Assert.Equal("SE123456", workbook.Worksheet("Instructions").Cell(17, 1).GetString());
        var blank = await codec.ReadAsync(template.FileName, new MemoryStream(template.Content), CancellationToken.None);
        Assert.Empty(blank.Rows);
        Assert.Contains(blank.Errors, issue => issue.Code == "NO_STUDENTS");
    }

    [Theory]
    [InlineData(1200)]
    [InlineData(10000)]
    public async Task One_Workbook_Accepts_Large_Lists_And_Ignores_Blank_Rows(int count)
    {
        var codec = new ExamStudentImportWorkbook();
        var bytes = Fill(codec.CreateTemplate().Content, sheet =>
        {
            for (var index = 0; index < count; index++)
            {
                // A blank row is permitted; the limit counts students, not physical row positions.
                var row = index + 3;
                sheet.Cell(row, 1).Value = $"SE{index:D6}";
                sheet.Cell(row, 2).Value = index % 2 == 0 ? 0 : 15;
            }
        });
        var result = await codec.ReadAsync("students.xlsx", new MemoryStream(bytes), CancellationToken.None);
        Assert.Equal(count, result.Rows.Count);
        Assert.Empty(result.Errors);
        Assert.All(result.Rows, row => Assert.Empty(row.Errors));
        Assert.Equal(3, result.Rows[0].RowNumber);
        Assert.Equal("SE000000", result.Rows[0].StudentCode);
        Assert.Equal(64, result.FileSha256.Length);
    }

    [Fact]
    public async Task More_Than_Ten_Thousand_Students_Is_Rejected()
    {
        var codec = new ExamStudentImportWorkbook();
        var bytes = Fill(codec.CreateTemplate().Content, sheet =>
        {
            for (var row = 2; row <= 10002; row++) sheet.Cell(row, 1).Value = $"SE{row:D6}";
        });
        await Assert.ThrowsAsync<InvalidRequestException>(() => codec.ReadAsync("students.xlsx", new MemoryStream(bytes), CancellationToken.None));
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("1441")]
    [InlineData("abc")]
    public async Task Invalid_Extra_Time_Has_Excel_Row_And_Column(string value)
    {
        var codec = new ExamStudentImportWorkbook();
        var bytes = Fill(codec.CreateTemplate().Content, sheet =>
        {
            sheet.Cell(4, 1).Value = "00001234";
            sheet.Cell(4, 2).Value = value;
        });
        var result = await codec.ReadAsync("students.xlsx", new MemoryStream(bytes), CancellationToken.None);
        var issue = Assert.Single(Assert.Single(result.Rows).Errors);
        Assert.Equal(4, issue.RowNumber);
        Assert.Equal("Extra Time Minutes", issue.Column);
        Assert.Equal("INVALID_EXTRA_TIME", issue.Code);
        Assert.Equal("00001234", result.Rows[0].StudentCode);
    }

    [Fact]
    public async Task Header_Numeric_Code_And_Long_Notes_Are_Not_Silently_Corrected()
    {
        var codec = new ExamStudentImportWorkbook();
        var template = codec.CreateTemplate();
        var bytes = Fill(template.Content, sheet => sheet.Cell(1, 1).Value = "userId");
        var invalid = await codec.ReadAsync(template.FileName, new MemoryStream(bytes), CancellationToken.None);
        Assert.Contains(invalid.Errors, issue => issue.Code == "INVALID_HEADER");
        bytes = Fill(template.Content, sheet =>
        {
            sheet.Cell(2, 1).Value = 1234;
            sheet.Cell(2, 3).Value = new string('x', 2001);
        });
        invalid = await codec.ReadAsync(template.FileName, new MemoryStream(bytes), CancellationToken.None);
        Assert.Contains(invalid.Rows[0].Errors, issue => issue.Code == "STUDENT_CODE_MUST_BE_TEXT");
        Assert.Contains(invalid.Rows[0].Errors, issue => issue.Code == "NOTES_TOO_LONG");
        Assert.Equal(2000, invalid.Rows[0].AccommodationNotes!.Length);
        bytes = Fill(template.Content, sheet => sheet.Cell(2, 1).Value = new string('x', 10000));
        invalid = await codec.ReadAsync(template.FileName, new MemoryStream(bytes), CancellationToken.None);
        Assert.Contains(invalid.Rows[0].Errors, issue => issue.Code == "INVALID_STUDENT_CODE");
        Assert.Equal(64, invalid.Rows[0].StudentCode.Length);
    }

    [Fact]
    public async Task Formula_External_Link_Macro_And_Oversized_Files_Are_Rejected()
    {
        var codec = new ExamStudentImportWorkbook();
        var template = codec.CreateTemplate();
        var formula = Fill(template.Content, sheet => sheet.Cell(2, 1).FormulaA1 = "1+1");
        await Assert.ThrowsAsync<InvalidRequestException>(() => codec.ReadAsync(template.FileName, new MemoryStream(formula), CancellationToken.None));
        foreach (var external in new[] { true, false })
        {
            using var changed = new MemoryStream();
            changed.Write(template.Content);
            using (var zip = new ZipArchive(changed, ZipArchiveMode.Update, true))
            {
                var entry = zip.CreateEntry(external ? "unsafe.rels" : "xl/vbaProject.bin");
                using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
                writer.Write(external ? "<Relationships><Relationship TargetMode=\"External\" Target=\"https://example.invalid\" /></Relationships>" : "macro");
            }
            await Assert.ThrowsAsync<InvalidRequestException>(() => codec.ReadAsync(template.FileName, new MemoryStream(changed.ToArray()), CancellationToken.None));
        }
        await Assert.ThrowsAsync<ExamStudentImportFileTooLargeException>(() => codec.ReadAsync("large.xlsx", new MemoryStream(new byte[ExamStudentImportWorkbook.MaximumFileBytes + 1]), CancellationToken.None));
        await Assert.ThrowsAsync<InvalidRequestException>(() => codec.ReadAsync("old.xls", new MemoryStream(template.Content), CancellationToken.None));
        await Assert.ThrowsAsync<InvalidRequestException>(() => codec.ReadAsync("empty.xlsx", new MemoryStream(), CancellationToken.None));
        await Assert.ThrowsAsync<InvalidRequestException>(() => codec.ReadAsync("broken.xlsx", new MemoryStream([1, 2, 3]), CancellationToken.None));
    }
}
