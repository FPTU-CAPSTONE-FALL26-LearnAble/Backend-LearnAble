using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml;
using ClosedXML.Excel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Questions.Import;

public sealed partial class QuestionImportWorkbook : IQuestionImportWorkbook
{
    public const int Version = 7;
    public const int MaximumRows = 500;
    public const int MaximumFileBytes = 5 * 1024 * 1024;
    public const int MaximumRequestBytes = MaximumFileBytes + 1024 * 1024;
    private const long MaximumExpandedBytes = 50 * 1024 * 1024;
    public static IReadOnlyList<string> Headers { get; } = Array.AsReadOnly(new[]
    {
        "Topic", "Exam Type", "Question Content", "Question Type", "Difficulty", "Default Score",
        "Option A", "Option B", "Option C", "Option D", "Option E", "Option F", "Correct Options",
        "Reference Answer", "Grading Criteria", "Max Words", "Answer Format", "Question Key"
    });

    public QuestionImportFile CreateTemplate(QuestionImportTemplate template)
    {
        using var workbook = new XLWorkbook();
        var examSheet = workbook.AddWorksheet("Exam");
        examSheet.Cell(1, 1).InsertData(new[] { new[] { "Field", "Value" }, new[] { "Scenario", template.Scenario ?? "" }, new[] { "Instructions", template.Instructions ?? "" }, new[] { "Purpose", template.Purpose.ToString() } });
        examSheet.Column(1).Width = 24; examSheet.Column(2).Width = 110;
        examSheet.Range("A1:B4").Style.Alignment.WrapText = true;
        examSheet.Rows(2, 3).Height = 90;
        examSheet.Cell(4, 2).CreateDataValidation().List("\"Official,Practice\"");
        var questions = workbook.AddWorksheet("Questions");
        var examples = workbook.AddWorksheet("Examples");
        FormatQuestions(questions);
        FormatQuestions(examples);
        WriteExamples(examples, template);
        WriteCodingExamples(examples, template);
        CreateCodingSheets(workbook);
        WriteInstructions(workbook.AddWorksheet("Instructions"), template);
        var lists = workbook.AddWorksheet("Lists");
        lists.Cell(1, 1).Value = "Topic Label";
        lists.Cell(1, 2).Value = "Topic ID";
        lists.Cell(1, 3).Value = "Exam Type Label";
        lists.Cell(1, 4).Value = "Exam Type ID";
        lists.Cell(1, 5).Value = "Question Type";
        lists.Cell(1, 6).Value = "Difficulty";
        WriteChoices(lists, template.Topics, 1);
        WriteChoices(lists, template.ExamTypes, 3);
        for (var index = 0; index < 3; index++)
        {
            lists.Cell(index + 2, 5).Value = new[] { "Single", "Multiple", "Essay" }[index];
            lists.Cell(index + 2, 6).Value = new[] { "Easy", "Medium", "Hard" }[index];
        }
        AddDropdown(workbook, questions, lists, "TopicChoices", 1, 1, template.Topics.Count);
        AddDropdown(workbook, questions, lists, "ExamTypeChoices", 3, 2, template.ExamTypes.Count);
        lists.Cell(5, 5).Value = "Coding";
        AddDropdown(workbook, questions, lists, "QuestionTypeChoices", 5, 4, 4);
        AddDropdown(workbook, questions, lists, "DifficultyChoices", 6, 5, 3);
        questions.Range(2, 6, 501, 6).CreateDataValidation().Decimal.Between(0, 99.99);
        questions.Range(2, 16, 501, 16).CreateDataValidation().WholeNumber.Between(1, int.MaxValue);
        lists.Cell(2, 7).Value = "Text";
        lists.Cell(3, 7).Value = "PlantUml";
        AddDropdown(workbook, questions, lists, "AnswerFormatChoices", 7, 17, 2);
        lists.Visibility = XLWorksheetVisibility.Hidden;
        var metadata = workbook.AddWorksheet("_Metadata");
        metadata.Cell(1, 1).Value = "TemplateVersion";
        metadata.Cell(1, 2).Value = Version.ToString(CultureInfo.InvariantCulture);
        metadata.Cell(2, 1).Value = "SubjectId";
        metadata.Cell(2, 2).Value = template.SubjectId.ToString();
        metadata.Visibility = XLWorksheetVisibility.VeryHidden;
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        var safeCode = Regex.Replace(template.SubjectCode, "[^a-zA-Z0-9_-]", "_");
        safeCode = safeCode[..Math.Min(safeCode.Length, 60)];
        return new QuestionImportFile($"LearnAble-{safeCode}-Questions-v{Version}.xlsx", output.ToArray());
    }

    public async Task<QuestionImportDocument> ReadAsync(string fileName, Stream input, CancellationToken cancellationToken)
    {
        if (!string.Equals(Path.GetExtension(fileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidRequestException("Only .xlsx workbooks are supported.");
        }
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(chunk, cancellationToken)) != 0)
        {
            if (buffer.Length + read > MaximumFileBytes)
            {
                throw new QuestionImportFileTooLargeException();
            }
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        if (buffer.Length == 0)
        {
            throw new InvalidRequestException("The workbook is empty.");
        }
        var bytes = buffer.ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        try
        {
            InspectArchive(bytes, cancellationToken);
            using (var packageStream = new MemoryStream(bytes))
            using (var package = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Open(packageStream, false))
            {
                if (package.WorkbookPart?.Workbook is null || package.WorkbookPart.WorksheetParts.Count() > 9)
                {
                    throw new InvalidRequestException("A supported Excel workbook with at most nine sheets is required.");
                }
            }
            using var stream = new MemoryStream(bytes);
            using var workbook = new XLWorkbook(stream);
            return Parse(workbook, hash, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidDataException or XmlException or FormatException or ArgumentException or InvalidOperationException or NotSupportedException or IOException or OverflowException or DocumentFormat.OpenXml.Packaging.OpenXmlPackageException or KeyNotFoundException)
        {
            throw new InvalidRequestException("The workbook is invalid or contains unsupported content. Download a new template.");
        }
    }

    private static void InspectArchive(byte[] bytes, CancellationToken cancellationToken)
    {
        using var input = new MemoryStream(bytes);
        using var archive = new ZipArchive(input, ZipArchiveMode.Read);
        if (archive.Entries.Count > 256 || archive.Entries.Sum(e => e.Length) > MaximumExpandedBytes)
        {
            throw new InvalidRequestException("The workbook expands beyond the supported limit.");
        }
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var budget = new ArchiveBudget();
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = entry.FullName;
            if (!names.Add(name) || name.Contains("..", StringComparison.Ordinal) ||
                (!name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".rels", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".psmdcp", StringComparison.OrdinalIgnoreCase)) ||
                name.StartsWith("xl/embeddings/", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("xl/drawings/", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("xl/connections.xml", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidRequestException("Macros, embedded objects and external connections are not supported.");
            }
            using var contents = entry.Open();
            using var bounded = new ArchiveReadStream(contents, budget);
            using var reader = XmlReader.Create(bounded, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaximumExpandedBytes
            });
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (reader.NodeType == XmlNodeType.Element)
                {
                    if (name.StartsWith("xl/worksheets/", StringComparison.OrdinalIgnoreCase) && reader.LocalName == "c")
                    {
                        budget.Cells++;
                    }
                    if (name == "xl/sharedStrings.xml" && reader.LocalName == "si")
                    {
                        budget.Strings++;
                    }
                    if (name == "xl/styles.xml" && reader.LocalName == "xf")
                    {
                        budget.Styles++;
                    }
                    if (budget.Cells > 100000 || budget.Strings > 100000 || budget.Styles > 10000)
                    {
                        throw new InvalidRequestException("The workbook contains too many cells, strings or styles.");
                    }
                    if (reader.GetAttribute("ContentType")?.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        throw new InvalidRequestException("Macro-enabled workbooks are not supported.");
                    }
                }
                if (reader.NodeType == XmlNodeType.Element &&
                    ((reader.LocalName == "f" && name.StartsWith("xl/worksheets/", StringComparison.OrdinalIgnoreCase)) ||
                     reader.GetAttribute("TargetMode") == "External"))
                {
                    throw new InvalidRequestException("Formulas and external links are not supported.");
                }
            }
        }
    }

    private sealed class ArchiveBudget
    {
        public long Bytes { get; set; }
        public int Cells { get; set; }
        public int Strings { get; set; }
        public int Styles { get; set; }
    }

    private sealed class ArchiveReadStream(Stream inner, ArchiveBudget budget) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = inner.Read(buffer, offset, count);
            budget.Bytes += read;
            if (budget.Bytes > MaximumExpandedBytes)
            {
                throw new InvalidRequestException("The workbook expands beyond the supported limit.");
            }
            return read;
        }

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static QuestionImportDocument Parse(XLWorkbook workbook, string hash, CancellationToken cancellationToken)
    {
        var issues = new List<QuestionImportIssue>();
        if (!workbook.TryGetWorksheet("Questions", out var sheet) ||
            !workbook.TryGetWorksheet("Lists", out var lists) ||
            !workbook.TryGetWorksheet("_Metadata", out var metadata))
        {
            throw new InvalidRequestException("Questions, Lists and _Metadata sheets are required.");
        }
        if (sheet.MergedRanges.Any())
        {
            issues.Add(new QuestionImportIssue(null, "Questions", "MERGED_CELLS", "Merged cells are not supported."));
        }
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        var metadataRows = metadata.LastRowUsed(XLCellsUsedOptions.Contents)?.RowNumber() ?? 0;
        if (metadataRows > 32)
        {
            throw new InvalidRequestException("The template metadata is invalid.");
        }
        for (var row = 1; row <= metadataRows; row++)
        {
            if (!entries.TryAdd(metadata.Cell(row, 1).GetString(), metadata.Cell(row, 2).GetString()))
            {
                issues.Add(new QuestionImportIssue(null, "_Metadata", "INVALID_TEMPLATE", "Template metadata keys must be unique."));
            }
        }
        var subjectId = Guid.Empty;
        var version = 0;
        if (!entries.TryGetValue("TemplateVersion", out var storedVersion) || !int.TryParse(storedVersion, out version) || version is not (3 or 4 or 5 or 6 or Version) ||
            !entries.TryGetValue("SubjectId", out var storedSubject) || !Guid.TryParse(storedSubject, out subjectId))
        {
            issues.Add(new QuestionImportIssue(null, "_Metadata", "INVALID_TEMPLATE", "The template version or subject metadata is invalid."));
        }
        var columnCount = version is 3 or 4 ? 17 : Headers.Count;
        var lastRow = sheet.LastRowUsed(XLCellsUsedOptions.Contents)?.RowNumber() ?? 1;
        if (lastRow > MaximumRows + 1 || (sheet.LastColumnUsed(XLCellsUsedOptions.Contents)?.ColumnNumber() ?? 0) > columnCount)
        {
            throw new InvalidRequestException("Use the columns for your template version and question rows 2 through 501.");
        }
        for (var column = 1; column <= columnCount; column++)
        {
            if (version is 3 or 4 && column == 17 && sheet.Cell(1, column).IsEmpty())
            {
                continue;
            }
            if (sheet.Cell(1, column).GetString() != Headers[column - 1])
            {
                issues.Add(new QuestionImportIssue(1, Headers[column - 1], "INVALID_HEADER", "Keep the exact template headers and column order."));
            }
        }
        var codingSheets = version >= 5 ? ReadCodingSheets(workbook, issues, cancellationToken) : null;
        var topics = ReadChoices(lists, 1, issues);
        var types = ReadChoices(lists, 3, issues);
        var rows = new List<QuestionImportRawRow>();
        for (var row = 2; row <= lastRow; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var values = Enumerable.Range(1, Headers.Count).Select(column => CellText(sheet.Cell(row, column))).ToArray();
            if (values.Any(v => !string.IsNullOrWhiteSpace(v)))
            {
                rows.Add(new QuestionImportRawRow(row, values));
            }
        }
        if (rows.Count == 0)
        {
            issues.Add(new QuestionImportIssue(null, "Questions", "NO_QUESTIONS", "Enter at least one question in Questions. Examples is not imported."));
        }
        var hasExamSheet = workbook.TryGetWorksheet("Exam", out var exam);
        QuestionPurpose? purpose = null;
        string? scenario = null;
        string? instructions = null;
        if (hasExamSheet)
        {
            if (exam!.LastRowUsed(XLCellsUsedOptions.Contents)?.RowNumber() > 4 ||
                exam.LastColumnUsed(XLCellsUsedOptions.Contents)?.ColumnNumber() > 2 ||
                exam.Cell(1, 1).GetString() != "Field" || exam.Cell(1, 2).GetString() != "Value" ||
                exam.Cell(2, 1).GetString() != "Scenario" || exam.Cell(3, 1).GetString() != "Instructions")
            {
                issues.Add(new(null, "Exam", "INVALID_EXAM_SHEET", "Use the Scenario and Instructions rows from the template.", "Exam"));
            }
            if (exam.Cell(4, 1).GetString() != "" || exam.Cell(4, 2).GetString() != "")
            {
                if (exam.Cell(4, 1).GetString() != "Purpose" || !Enum.TryParse<QuestionPurpose>(exam.Cell(4, 2).GetString(), true, out var parsedPurpose) || !Enum.IsDefined(parsedPurpose))
                { issues.Add(new(null, "Purpose", "INVALID_PURPOSE", "Choose Official or Practice in Exam!B4.", "Exam")); }
                else { purpose = parsedPurpose; }
            }
            scenario = exam.Cell(2, 2).GetString();
            instructions = exam.Cell(3, 2).GetString();
            if (scenario.Length > 32767 || instructions.Length > 10000 || exam.MergedRanges.Any())
            {
                issues.Add(new(null, "Exam", "INVALID_SCENARIO", "Scenario allows 32767 characters per Excel cell and instructions 10000. Do not merge cells.", "Exam"));
            }
        }
        return new QuestionImportDocument(hash, subjectId, version, topics, types, rows, issues, codingSheets, hasExamSheet, string.IsNullOrWhiteSpace(scenario) ? null : scenario.Trim(), string.IsNullOrWhiteSpace(instructions) ? null : instructions.Trim(), purpose);
    }

    private static string CellText(IXLCell cell)
    {
        return cell.DataType == XLDataType.Number
            ? Convert.ToDecimal(cell.GetDouble()).ToString(CultureInfo.InvariantCulture)
            : cell.GetString();
    }

    private static Dictionary<string, Guid> ReadChoices(IXLWorksheet sheet, int column, List<QuestionImportIssue> issues)
    {
        var choices = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var lastRow = sheet.LastRowUsed(XLCellsUsedOptions.Contents)?.RowNumber() ?? 1;
        if (lastRow > 10001)
        {
            throw new InvalidRequestException("The template catalog is too large.");
        }
        for (var row = 2; row <= lastRow; row++)
        {
            var label = sheet.Cell(row, column).GetString().Trim();
            var value = sheet.Cell(row, column + 1).GetString();
            if (label.Length == 0 && value.Length == 0)
            {
                continue;
            }
            if (label.Length == 0 || !Guid.TryParse(value, out var id) || id == Guid.Empty || !choices.TryAdd(label, id))
            {
                issues.Add(new QuestionImportIssue(null, "Lists", "INVALID_MAPPING", "Catalog labels must be unique and map to valid identifiers."));
            }
        }
        return choices;
    }

    private static void FormatQuestions(IXLWorksheet sheet)
    {
        for (var column = 1; column <= Headers.Count; column++)
        {
            sheet.Cell(1, column).Value = Headers[column - 1];
        }
        sheet.Range(1, 1, 1, Headers.Count).Style.Font.Bold = true;
        sheet.Range(1, 1, 1, Headers.Count).Style.Fill.BackgroundColor = XLColor.LightBlue;
        sheet.Columns(1, Headers.Count).Width = 24;
        sheet.Column(3).Width = 65;
        sheet.Columns(14, 15).Width = 65;
        sheet.Range(1, 1, 501, Headers.Count).Style.Alignment.WrapText = true;
        sheet.Range(2, 6, 501, 6).Style.NumberFormat.Format = "0.00";
        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, 501, Headers.Count).SetAutoFilter();
    }

    private static void WriteChoices(IXLWorksheet sheet, IReadOnlyList<QuestionImportChoice> choices, int column)
    {
        for (var index = 0; index < choices.Count; index++)
        {
            sheet.Cell(index + 2, column).Value = choices[index].Label;
            sheet.Cell(index + 2, column + 1).Value = choices[index].Id.ToString();
        }
    }

    private static void AddDropdown(XLWorkbook workbook, IXLWorksheet questions, IXLWorksheet lists, string name, int sourceColumn, int targetColumn, int count)
    {
        var source = lists.Range(2, sourceColumn, count + 1, sourceColumn);
        workbook.DefinedNames.Add(name, source);
        var validation = questions.Range(2, targetColumn, 501, targetColumn).CreateDataValidation();
        validation.List(name);
        validation.ShowErrorMessage = true;
        validation.ErrorStyle = XLErrorStyle.Stop;
        validation.ErrorTitle = "Select a listed value";
        validation.ErrorMessage = "Choose a value from the dropdown list.";
    }

    private static void WriteExamples(IXLWorksheet sheet, QuestionImportTemplate template)
    {
        var topic = template.Topics[0].Label;
        var type = template.ExamTypes[0].Label;
        string?[][] rows =
        [
            [topic, type, "Which SQL statement retrieves data from a table?", "Single", "Easy", "1", "SELECT", "INSERT", "UPDATE", "DELETE", null, null, "A", null, null, null],
            [topic, type, "Which of the following are ACID properties?", "Multiple", "Medium", "2", "Atomicity", "Consistency", "Availability", "Durability", null, null, "A,B,D", null, null, null],
            [topic, type, "Explain transaction atomicity using a bank transfer example.", "Essay", "Hard", "5", null, null, null, null, null, null, null, "All operations succeed together or are rolled back together.", "Correct definition, clear example and rollback explanation.", "200"]
        ];
        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < rows[row].Length; column++)
            {
                if (rows[row][column] is { } value)
                {
                    sheet.Cell(row + 2, column + 1).Value = value;
                }
            }
        }
    }

    private static void WriteInstructions(IXLWorksheet sheet, QuestionImportTemplate template)
    {
        string[][] instructions =
        [
            ["Subject", $"{template.SubjectCode} — {template.SubjectName}"],
            ["Workflow", "Fill Questions and optionally Exam, validate, review, then confirm import. Questions creates bank drafts; Exam updates the selected Draft paper."],
            ["Scenario", "Exam: shared Scenario (B2) and Instructions (B3) for Essay Text or PlantUml. Select examPaperId and supply paperRevision on import. Questions are not automatically selected into the paper."],
            ["Dropdowns", "Select Topic, Exam Type, Question Type and Difficulty. Do not edit Lists or _Metadata. Lists reflect download time, not live database data."],
            ["Single", "At least two consecutive choices from A. Exactly one correct letter, for example A."],
            ["Multiple", "At least two consecutive choices from A. At least two correct letters, for example A,B,D."],
            ["Essay", "Leave all options and Correct Options blank. Answer Format: Text (default) or PlantUml. PlantUml must leave Max Words blank. Source code is stored as text, not executed or rendered."],
            ["Limits", "XLSX only; 5 MB upload; 500 question rows (2-501); six options A-F. No formulas, macros, external links or merged question cells."],
            ["Default Score", "Enter 0 to 99.99 with up to two decimal places. This is the question-bank default, not the paper-specific score."],
            ["Duplicates", "Matching text within the same Topic and Exam Type produces warnings. Review and explicitly acknowledge them; no automatic merge or deletion."],
            ["Audio", "Audio generation is queued for imported questions and paper Scenario. Scenario audio must be Ready before publishing or sealing."],
            ["Safety", "All rows are saved together or none. Current catalog and permissions are checked again on import. Do not repeatedly submit an import."],
            ["Text", "Text is preserved as plain text, maximum 32,767 characters per cell. Do not rename headers or reorder columns."],
            ["Coding", "Use a unique Question Key and repeat it in all three Coding sheets. Leave choice and Essay fields blank."],
            ["Examples", "Adapt the examples before copying into Questions. Coding examples use the matching rows shown below. Examples is never imported."]
        ];
        for (var row = 0; row < instructions.Length; row++)
        {
            sheet.Cell(row + 1, 1).Value = instructions[row][0];
            sheet.Cell(row + 1, 2).Value = instructions[row][1];
        }
        sheet.Column(1).Width = 24;
        sheet.Column(1).Style.Font.Bold = true;
        sheet.Column(2).Width = 110;
        sheet.RangeUsed()!.Style.Alignment.WrapText = true;
        sheet.Rows(1, instructions.Length).Height = 45;
        WriteCodingInstructions(sheet, instructions.Length + 2);
    }
}
