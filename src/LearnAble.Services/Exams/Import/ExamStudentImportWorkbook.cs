using System.Globalization;
using System.Security.Cryptography;
using System.Xml;
using ClosedXML.Excel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace LearnAble.BE.Services.Exams.Import;

public sealed partial class ExamStudentImportWorkbook(ILogger<ExamStudentImportWorkbook>? logger = null) : IExamStudentImportWorkbook
{
    public const int MaximumRows = 10000;
    public const int MaximumFileBytes = 5 * 1024 * 1024;
    public const int MaximumRequestBytes = MaximumFileBytes + 1024 * 1024;
    public static IReadOnlyList<string> Headers { get; } = Array.AsReadOnly(new[]
    {
        "Student Code", "Extra Time Minutes", "Accommodation Notes"
    });

    public ExamStudentImportFile CreateTemplate()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Students");
        for (var column = 1; column <= Headers.Count; column++)
        {
            sheet.Cell(1, column).Value = Headers[column - 1];
        }
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Range("A1:C1").Style.Fill.BackgroundColor = XLColor.LightSteelBlue;
        sheet.Column(1).Width = 24;
        sheet.Column(1).Style.NumberFormat.Format = "@";
        sheet.Column(2).Width = 24;
        sheet.Column(2).Style.NumberFormat.Format = "0";
        sheet.Column(3).Width = 65;
        sheet.Column(3).Style.Alignment.WrapText = true;
        sheet.SheetView.FreezeRows(1);
        sheet.Range("A1:C1").SetAutoFilter();
        sheet.Range(2, 2, MaximumRows + 1, 2).CreateDataValidation().WholeNumber.Between(0, 1440);
        sheet.Range(2, 3, MaximumRows + 1, 3).CreateDataValidation().TextLength.Between(0, 2000);

        var instructions = workbook.AddWorksheet("Instructions");
        instructions.Column(1).Width = 27;
        instructions.Column(2).Width = 25;
        instructions.Column(3).Width = 90;
        instructions.Cell(1, 1).Value = "LearnAble - Exam Student Import";
        instructions.Cell(1, 1).Style.Font.Bold = true;
        var notes = new[]
        {
            "Examiner: enter existing student codes in the Students sheet. Do not enter UUIDs or names.",
            $"Maximum students: {MaximumRows.ToString("N0", CultureInfo.InvariantCulture)} non-empty rows per file. Maximum file size: 5 MB (.xlsx).",
            "Keep the three headers unchanged in row 1. Keep Student Code as Text to preserve leading zeroes.",
            "Extra Time Minutes: optional whole number from 0 to 1440; blank means 0. Use approved extra time only.",
            "Accommodation Notes: optional, at most 2000 characters. A note does not reserve a particular seat.",
            "Each code must appear once. Blank rows are ignored. Do not use formulas, macros, images or external links.",
            "Students must be Active, have a StudentProfile, be Studying and belong to the Examiner's university.",
            "Validation only resolves the list. It does not create users, enrollments, shifts or schedules.",
            "Fix every error before continuing. Time conflicts and full exam duration are checked during bulk preview/create.",
            "The template has no hidden exam identifier; choose the intended ExamSubject in the application.",
            "EXAMPLES ONLY: the following codes are fictitious. The Students sheet is intentionally blank."
        };
        for (var index = 0; index < notes.Length; index++)
        {
            instructions.Range(index + 3, 1, index + 3, 3).Merge();
            instructions.Cell(index + 3, 1).Value = notes[index];
            instructions.Row(index + 3).Height = 30;
            instructions.Row(index + 3).Style.Alignment.WrapText = true;
        }
        for (var column = 1; column <= Headers.Count; column++)
        {
            instructions.Cell(16, column).Value = Headers[column - 1];
        }
        instructions.Row(16).Style.Font.Bold = true;
        instructions.Cell(17, 1).Value = "SE123456";
        instructions.Cell(17, 2).Value = 0;
        instructions.Cell(18, 1).Value = "SE123457";
        instructions.Cell(18, 2).Value = 15;
        instructions.Cell(18, 3).Value = "Approved extra time";
        instructions.Cell(19, 1).Value = "SE123458";
        instructions.Cell(19, 2).Value = 0;
        instructions.Cell(19, 3).Value = "Requires accessible seating";
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return new("LearnAble-Exam-Students-v1.xlsx", output.ToArray());
    }

    public async Task<ExamStudentImportDocument> ReadAsync(string fileName, Stream input, CancellationToken cancellationToken)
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
                throw new ExamStudentImportFileTooLargeException();
            }
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        if (buffer.Length == 0)
        {
            throw new InvalidRequestException("The workbook is empty.");
        }
        var bytes = buffer.ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var stage = "archive-inspection";
        try
        {
            ExamImportWorkbookArchive.Inspect(bytes, cancellationToken);
            using var stream = new MemoryStream(bytes);
            stage = "workbook-load";
            using var workbook = new XLWorkbook(stream);
            stage = "student-sheet-parse";
            return Parse(workbook, hash, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidDataException or XmlException or FormatException or ArgumentException or
            InvalidOperationException or NotSupportedException or IOException or OverflowException or KeyNotFoundException or
            DocumentFormat.OpenXml.Packaging.OpenXmlPackageException)
        {
            // Parser messages can contain cell values. Log types and stack locations, never filename, bytes or messages.
            logger?.LogWarning("Student workbook rejected at {ImportStage}. ExceptionType={ExceptionType}; RootExceptionType={RootExceptionType}; ParserStack={ParserStack}",
                stage, exception.GetType().FullName, exception.GetBaseException().GetType().FullName, exception.StackTrace);
            throw new InvalidRequestException("The workbook is invalid or contains unsupported content. Download a new template.");
        }
    }

    private static ExamStudentImportDocument Parse(XLWorkbook workbook, string hash, CancellationToken cancellationToken)
    {
        var errors = new List<ExamStudentImportIssueDto>();
        var rows = new List<ExamStudentImportSourceRow>();
        if (!workbook.TryGetWorksheet("Students", out var sheet))
        {
            errors.Add(new(null, "Students", "MISSING_SHEET", "The Students sheet is required."));
            return new(hash, rows, errors);
        }
        if (workbook.Worksheets.Count > 8 || sheet.MergedRanges.Any())
        {
            errors.Add(new(null, "Students", "UNSUPPORTED_LAYOUT", "Use at most eight sheets and no merged cells in Students."));
        }
        if ((sheet.LastColumnUsed(XLCellsUsedOptions.Contents)?.ColumnNumber() ?? 0) > Headers.Count)
        {
            errors.Add(new(null, "Students", "UNEXPECTED_COLUMNS", "Only the three template columns are supported."));
        }
        for (var column = 1; column <= Headers.Count; column++)
        {
            if (sheet.Cell(1, column).GetString() != Headers[column - 1])
            {
                errors.Add(new(1, Headers[column - 1], "INVALID_HEADER", "Keep the exact template headers in the original order."));
            }
        }
        if (errors.Count > 0)
        {
            return new(hash, rows, errors);
        }
        foreach (var source in sheet.RowsUsed(XLCellsUsedOptions.Contents).Where(row => row.RowNumber() > 1))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var cells = Enumerable.Range(1, Headers.Count).Select(source.Cell).ToArray();
            if (cells.All(cell => string.IsNullOrWhiteSpace(cell.GetString())))
            {
                continue;
            }
            if (rows.Count == MaximumRows)
            {
                throw new InvalidRequestException($"The workbook contains more than {MaximumRows} non-empty student rows.");
            }
            var rowNumber = source.RowNumber();
            var issues = new List<ExamStudentImportIssueDto>();
            void Error(string column, string code, string message) => issues.Add(new(rowNumber, column, code, message));
            var code = cells[0].GetString().Trim();
            if (code.Length is 0 or > 20)
            {
                Error(Headers[0], "INVALID_STUDENT_CODE", "A student code of 1 to 20 characters is required.");
            }
            else if (cells[0].DataType != XLDataType.Text)
            {
                Error(Headers[0], "STUDENT_CODE_MUST_BE_TEXT", "Store student codes as Text to preserve leading zeroes.");
            }
            var minutesText = cells[1].GetString().Trim();
            var minutes = 0;
            if (minutesText.Length > 0 && (cells[1].DataType is not (XLDataType.Text or XLDataType.Number) ||
                !int.TryParse(minutesText, NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes) || minutes is < 0 or > 1440))
            {
                Error(Headers[1], "INVALID_EXTRA_TIME", "Extra time must be a whole number from 0 to 1440, or blank.");
                minutes = 0;
            }
            var notes = string.IsNullOrWhiteSpace(cells[2].GetString()) ? null : cells[2].GetString().Trim();
            if (notes?.Length > 2000)
            {
                Error(Headers[2], "NOTES_TOO_LONG", "Accommodation Notes must contain at most 2000 characters.");
                notes = notes[..2000];
            }
            // Bound invalid previews too: a shared Excel string repeated across 10,000 rows
            // must not turn a small upload into a response containing hundreds of megabytes.
            if (code.Length > 64)
            {
                code = code[..64];
            }
            rows.Add(new(rowNumber, code, minutes, notes, issues));
        }
        if (rows.Count == 0)
        {
            errors.Add(new(null, "Students", "NO_STUDENTS", "Enter at least one student row in Students."));
        }
        return new(hash, rows, errors);
    }
}
