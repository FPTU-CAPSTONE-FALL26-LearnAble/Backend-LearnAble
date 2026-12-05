using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Questions.Import;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class QuestionImportWorkbookTests
{
    [Theory]
    [InlineData("Official", false, "Official", false)]
    [InlineData("Practice", false, "Practice", false)]
    [InlineData("Other", false, null, true)]
    [InlineData("", true, null, false)]
    public async Task PurposeIsValidatedAndLegacyWorkbooksRemainUnspecified(string value, bool legacy, string? expected, bool invalid)
    {
        var codec = new QuestionImportWorkbook();
        using var source = new MemoryStream(FillExamples(codec.CreateTemplate(Catalog()).Content));
        using var workbook = new XLWorkbook(source);
        var sheet = workbook.Worksheet("Exam");
        if (legacy)
        {
            sheet.Row(4).Delete();
            workbook.Worksheet("_Metadata").Cell(1, 2).Value = 6;
        }
        else { sheet.Cell(4, 2).Value = value; }
        using var stream = new MemoryStream();
        workbook.SaveAs(stream); stream.Position = 0;
        var document = await codec.ReadAsync("purpose.xlsx", stream, CancellationToken.None);
        Assert.Equal(expected, document.Purpose?.ToString());
        Assert.Equal(invalid, document.Issues.Any(x => x.Code == "INVALID_PURPOSE"));
    }

    internal static QuestionImportTemplate Catalog() => new(Guid.NewGuid(), "DBI202", "Database Systems",
        new[] { new QuestionImportChoice("SQL Basics [1]", Guid.NewGuid()) },
        new[] { new QuestionImportChoice("Midterm (MID) [1]", Guid.NewGuid()) });

    internal static byte[] FillExamples(byte[] template, Action<IXLWorksheet>? change = null)
    {
        using var source = new MemoryStream(template);
        using var workbook = new XLWorkbook(source);
        var questions = workbook.Worksheet("Questions");
        var examples = workbook.Worksheet("Examples");
        for (var row = 2; row <= 4; row++)
        {
            for (var column = 1; column <= 16; column++)
            {
                questions.Cell(row, column).Value = examples.Cell(row, column).Value;
            }
        }
        change?.Invoke(questions);
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public async Task LegacyTemplateRemainsReadable(int version)
    {
        var codec = new QuestionImportWorkbook();
        var template = codec.CreateTemplate(Catalog());
        using var original = new MemoryStream(FillExamples(template.Content));
        using var workbook = new XLWorkbook(original);
        workbook.Worksheet("Questions").Column(18).Delete();
        if (version == 3)
        {
            workbook.Worksheet("Questions").Column(17).Delete();
        }
        workbook.Worksheet("_Metadata").Cell(1, 2).Value = version;
        workbook.Worksheet("CodingSettings").Delete();
        workbook.Worksheet("CodingStarterCodes").Delete();
        workbook.Worksheet("CodingTestCases").Delete();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        var document = await codec.ReadAsync("legacy.xlsx", stream, CancellationToken.None);
        Assert.Empty(document.Issues);
        Assert.Equal(3, document.Rows.Count);
        Assert.Equal("", document.Rows[2].Cells[16]);
    }

    [Fact]
    public async Task Template_Roundtrips_Examples_With_Dropdowns_And_No_Manual_ID_Columns()
    {
        var codec = new QuestionImportWorkbook();
        var catalog = Catalog();
        var template = codec.CreateTemplate(catalog);
        using (var input = new MemoryStream(template.Content))
        using (var workbook = new XLWorkbook(input))
        {
            Assert.Equal(1, workbook.Worksheet("Questions").LastRowUsed(XLCellsUsedOptions.Contents)!.RowNumber());
            Assert.Equal(6, workbook.Worksheet("Examples").LastRowUsed(XLCellsUsedOptions.Contents)!.RowNumber());
            Assert.Equal(7, workbook.Worksheet("Questions").DataValidations.Count());
            Assert.Equal(XLWorksheetVisibility.Hidden, workbook.Worksheet("Lists").Visibility);
            Assert.Equal(XLWorksheetVisibility.VeryHidden, workbook.Worksheet("_Metadata").Visibility);
            Assert.DoesNotContain(QuestionImportWorkbook.Headers, h => h.Contains("Id", StringComparison.Ordinal));
        }
        using var filled = new MemoryStream(FillExamples(template.Content, sheet => sheet.Cell(2, 6).Value = 0.1));
        var document = await codec.ReadAsync(template.FileName, filled, CancellationToken.None);
        Assert.Empty(document.Issues);
        Assert.Equal(3, document.Rows.Count);
        Assert.Equal("0.1", document.Rows[0].Cells[5]);
        Assert.Equal(catalog.SubjectId, document.SubjectId);
        Assert.Equal(catalog.Topics[0].Id, document.Topics.Values.Single());
    }

    [Fact]
    public async Task Formulas_Are_Rejected_Without_Evaluation()
    {
        var codec = new QuestionImportWorkbook();
        var template = codec.CreateTemplate(Catalog());
        using var input = new MemoryStream(FillExamples(template.Content, sheet => sheet.Cell(2, 3).FormulaA1 = "1+1"));
        var error = await Assert.ThrowsAsync<InvalidRequestException>(() => codec.ReadAsync("questions.xlsx", input, CancellationToken.None));
        Assert.Contains("Formulas", error.Message);
    }

    [Fact]
    public async Task Expanded_Archive_Limit_Is_Checked_Before_Opening_Workbook()
    {
        using var input = new MemoryStream();
        using (var zip = new ZipArchive(input, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry("huge.xml");
            using var output = entry.Open();
            var chunk = new byte[1024 * 1024];
            for (var index = 0; index < 51; index++)
            {
                output.Write(chunk);
            }
        }
        input.Position = 0;
        await Assert.ThrowsAsync<InvalidRequestException>(() => new QuestionImportWorkbook().ReadAsync("questions.xlsx", input, CancellationToken.None));
    }

    [Fact]
    public async Task Unknown_Version_And_Duplicate_Headers_Are_Validation_Errors()
    {
        var codec = new QuestionImportWorkbook();
        var template = codec.CreateTemplate(Catalog());
        using var source = new MemoryStream(FillExamples(template.Content));
        using var workbook = new XLWorkbook(source);
        workbook.Worksheet("_Metadata").Cell(1, 2).Value = "999";
        workbook.Worksheet("Questions").Cell(1, 2).Value = "Topic";
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        var result = await codec.ReadAsync("questions.xlsx", stream, CancellationToken.None);
        Assert.Contains(result.Issues, issue => issue.Code == "INVALID_TEMPLATE");
        Assert.Contains(result.Issues, issue => issue.Code == "INVALID_HEADER");
    }

    [Theory]
    [InlineData(501, true)]
    [InlineData(502, false)]
    public async Task Last_Allowed_Question_Row_Is_Enforced(int row, bool allowed)
    {
        var codec = new QuestionImportWorkbook();
        var template = codec.CreateTemplate(Catalog());
        using var input = new MemoryStream(FillExamples(template.Content, sheet => sheet.Cell(row, 3).Value = "Boundary row"));
        if (allowed)
        {
            var document = await codec.ReadAsync("questions.xlsx", input, CancellationToken.None);
            Assert.Equal(row, document.Rows.Last().RowNumber);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidRequestException>(() => codec.ReadAsync("questions.xlsx", input, CancellationToken.None));
        }
    }

    [Fact]
    public async Task External_Relationships_And_NonWorkbook_Zips_Are_Rejected()
    {
        foreach (var external in new[] { false, true })
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                using var writer = new StreamWriter(zip.CreateEntry(external ? "_rels/.rels" : "other.xml").Open(), Encoding.UTF8);
                writer.Write(external ? "<Relationships><Relationship TargetMode=\"External\" Target=\"https://example.com\" /></Relationships>" : "<other />");
            }
            stream.Position = 0;
            await Assert.ThrowsAsync<InvalidRequestException>(() => new QuestionImportWorkbook().ReadAsync("questions.xlsx", stream, CancellationToken.None));
        }
    }
}
