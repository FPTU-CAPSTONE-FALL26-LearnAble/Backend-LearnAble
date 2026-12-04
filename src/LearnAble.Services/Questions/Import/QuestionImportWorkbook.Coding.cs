using ClosedXML.Excel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Questions.Import;

public sealed partial class QuestionImportWorkbook
{
    internal const string SettingsSheet = "CodingSettings";
    internal const string StarterSheet = "CodingStarterCodes";
    internal const string TestsSheet = "CodingTestCases";

    private static readonly (string Name, string[] Columns, int RowsPerQuestion)[] CodingLayouts =
    [
        (SettingsSheet, ["Question Key", "Input Description", "Output Description", "Constraints", "CPU Seconds", "Wall Seconds", "Memory KB"], 1),
        (StarterSheet, ["Question Key", "Language Code", "Starter Code"], Coding.CodingLanguageRegistry.Catalog.Count),
        (TestsSheet, ["Question Key", "Input", "Expected Output", "Weight", "Is Public"], 20)
    ];

    private static void CreateCodingSheets(XLWorkbook workbook)
    {
        foreach (var (name, columns, _) in CodingLayouts)
        {
            var sheet = workbook.AddWorksheet(name);
            sheet.Cell(1, 1).InsertData(new[] { columns });
            sheet.Range(1, 1, 1, columns.Length).Style.Font.Bold = true;
            sheet.Range(1, 1, 1, columns.Length).Style.Fill.BackgroundColor = XLColor.LightBlue;
            sheet.Columns(1, columns.Length).Width = 24;
            sheet.SheetView.FreezeRows(1);
            if (name == TestsSheet || name == StarterSheet)
            {
                var first = name == TestsSheet ? 2 : 3;
                sheet.Columns(first, 3).Style.NumberFormat.Format = "@";
            }
        }
    }

    private static Dictionary<string, IReadOnlyList<QuestionImportRawRow>> ReadCodingSheets(XLWorkbook workbook,
        List<QuestionImportIssue> issues, CancellationToken ct)
    {
        var sheets = new Dictionary<string, IReadOnlyList<QuestionImportRawRow>>(StringComparer.Ordinal);
        foreach (var (name, columns, limit) in CodingLayouts)
        {
            var rows = new List<QuestionImportRawRow>();
            sheets.Add(name, rows);
            if (!workbook.TryGetWorksheet(name, out var sheet))
            {
                issues.Add(new(null, "Sheet", "MISSING_CODING_SHEET", "Use all sheets from the v5 template.", name));
                continue;
            }
            var last = sheet.LastRowUsed(XLCellsUsedOptions.Contents)?.RowNumber() ?? 1;
            if (last > MaximumRows * limit + 1 || (sheet.LastColumnUsed(XLCellsUsedOptions.Contents)?.ColumnNumber() ?? 0) > columns.Length)
            {
                throw new InvalidRequestException($"{name} exceeds the supported number of rows or columns.");
            }
            if (sheet.MergedRanges.Any())
            {
                issues.Add(new(null, "Sheet", "MERGED_CELLS", "Merged cells are not supported.", name));
            }
            for (var column = 1; column <= columns.Length; column++)
            {
                if (sheet.Cell(1, column).GetString() != columns[column - 1])
                {
                    issues.Add(new(1, columns[column - 1], "INVALID_HEADER", "Keep the exact template headers and column order.", name));
                }
            }
            for (var row = 2; row <= last; row++)
            {
                ct.ThrowIfCancellationRequested();
                var cells = Enumerable.Range(1, columns.Length).Select(column => CellText(sheet.Cell(row, column))).ToArray();
                if (cells.Any(value => value.Length > 0))
                {
                    rows.Add(new(row, cells));
                }
            }
        }
        return sheets;
    }

    private static void WriteCodingExamples(IXLWorksheet sheet, QuestionImportTemplate template)
    {
        var prompts = new[] { "Read two integers on one line and print their sum.", "Read n, then n integers on the next line. Print the largest integer." };
        for (var index = 0; index < prompts.Length; index++)
        {
            var row = index + 5;
            sheet.Cell(row, 1).InsertData(new[] { new[] { template.Topics[0].Label, template.ExamTypes[0].Label, prompts[index], "Coding", "Easy", "2" } });
            sheet.Cell(row, 18).Value = $"CODE_00{index + 1}";
        }
    }

    private static void WriteCodingInstructions(IXLWorksheet sheet, int row)
    {
        string[][] examples =
        [
            [SettingsSheet, "CODE_001 | Two integers on one line | Their sum | -1000 to 1000 | 1 | 3 | 64000"],
            [StarterSheet, "CODE_001 | python3 | a, b = map(int, input().split())"],
            [TestsSheet, "CODE_001 | 1 2 | 3 | 1 | TRUE"],
            [TestsSheet, "CODE_001 | -4 2 | -2 | 2 | FALSE"],
            [SettingsSheet, "CODE_002 | n, then n integers on the next line | Maximum integer | 1 <= n <= 1000 | 1 | 3 | 64000"],
            [StarterSheet, "CODE_002 | python3 | n = int(input())"],
            [TestsSheet, "CODE_002 | 3 then a new line with 2 7 1 | 7 | 1 | TRUE"],
            [TestsSheet, "CODE_002 | 2 then a new line with -3 -5 | -3 | 2 | FALSE"],
            ["Test rows", "Use 2–20 tests per question with at least one TRUE (public) and one FALSE (hidden). Use Alt+Enter for line breaks inside a cell."]
        ];
        sheet.Cell(row, 1).InsertData(examples);
        sheet.Range(row, 1, row + examples.Length - 1, 2).Style.Alignment.WrapText = true;
        sheet.Rows(row, row + examples.Length - 1).Height = 32;
    }
}
