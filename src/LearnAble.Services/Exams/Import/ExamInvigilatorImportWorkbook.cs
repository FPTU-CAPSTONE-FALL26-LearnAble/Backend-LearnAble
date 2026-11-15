using System.Security.Cryptography;
using System.Xml;
using ClosedXML.Excel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Exams.Import;

public sealed class ExamInvigilatorImportWorkbook : IExamInvigilatorImportWorkbook
{
    public const int MaximumRows = 500;
    public const int MaximumFileBytes = 5 * 1024 * 1024;
    public const int MaximumRequestBytes = MaximumFileBytes + 1024 * 1024;
    public const string SheetName = "Invigilators";
    public const string Header = "Lecturer Code";

    public ExamInvigilatorImportFile CreateTemplate()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet(SheetName);
        sheet.Cell(1, 1).Value = Header;
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Column(1).Width = 28;
        sheet.Column(1).Style.NumberFormat.Format = "@";
        sheet.SheetView.FreezeRows(1);
        var instructions = workbook.AddWorksheet("Instructions");
        instructions.Column(1).Width = 110;
        instructions.Cell(1, 1).Value = "Enter up to 500 existing lecturer codes as Text in Invigilators. Maximum file size: 5 MB (.xlsx).";
        instructions.Cell(2, 1).Value = "Keep the Lecturer Code header. Each code must appear once. Do not use formulas or external links.";
        instructions.Cell(3, 1).Value = "Validation does not create accounts or assignments. Allocation checks availability again before saving.";
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return new ExamInvigilatorImportFile("LearnAble-Exam-Invigilators-v1.xlsx", output.ToArray());
    }

    public async Task<ExamInvigilatorImportDocument> ReadAsync(string fileName, Stream input, CancellationToken cancellationToken)
    {
        if (!string.Equals(Path.GetExtension(fileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidRequestException("Only .xlsx workbooks are supported.");
        }
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int count;
        while ((count = await input.ReadAsync(chunk, cancellationToken)) != 0)
        {
            if (buffer.Length + count > MaximumFileBytes)
            {
                throw new ExamInvigilatorImportFileTooLargeException();
            }
            await buffer.WriteAsync(chunk.AsMemory(0, count), cancellationToken);
        }
        if (buffer.Length == 0)
        {
            throw new InvalidRequestException("The workbook is empty.");
        }
        var bytes = buffer.ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        try
        {
            ExamImportWorkbookArchive.Inspect(bytes, cancellationToken);
            using var stream = new MemoryStream(bytes);
            using var workbook = new XLWorkbook(stream);
            return Parse(workbook, hash, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidDataException or XmlException or FormatException or ArgumentException or
            InvalidOperationException or NotSupportedException or IOException or OverflowException or KeyNotFoundException or
            DocumentFormat.OpenXml.Packaging.OpenXmlPackageException)
        {
            throw new InvalidRequestException("The workbook is invalid or contains unsupported content. Download a new template.");
        }
    }

    private static ExamInvigilatorImportDocument Parse(XLWorkbook workbook, string hash, CancellationToken cancellationToken)
    {
        var errors = new List<ExamInvigilatorImportIssueDto>();
        var rows = new List<ExamInvigilatorSourceRow>();
        if (!workbook.TryGetWorksheet(SheetName, out var sheet))
        {
            errors.Add(new(null, SheetName, "MISSING_SHEET", "The Invigilators sheet is required."));
            return new(hash, rows, errors);
        }
        if (workbook.Worksheets.Count > 8 || sheet.MergedRanges.Any() ||
            (sheet.LastColumnUsed(XLCellsUsedOptions.Contents)?.ColumnNumber() ?? 0) > 1 || sheet.Cell(1, 1).GetString() != Header)
        {
            errors.Add(new(1, Header, "INVALID_LAYOUT", "Keep the exact template header, one column, at most eight sheets and no merged cells."));
            return new(hash, rows, errors);
        }
        foreach (var source in sheet.RowsUsed(XLCellsUsedOptions.Contents).Where(row => row.RowNumber() > 1))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var cell = source.Cell(1);
            var code = cell.GetString().Trim();
            if (code.Length == 0)
            {
                continue;
            }
            if (rows.Count == MaximumRows)
            {
                throw new InvalidRequestException("The workbook contains more than 500 non-empty invigilator rows.");
            }
            var issues = new List<ExamInvigilatorImportIssueDto>();
            if (code.Length > 20 || cell.DataType != XLDataType.Text)
            {
                issues.Add(new(source.RowNumber(), Header, "INVALID_LECTURER_CODE", "Store a lecturer code of 1 to 20 characters as Text."));
            }
            rows.Add(new(source.RowNumber(), code.Length > 64 ? code[..64] : code, issues));
        }
        if (rows.Count == 0)
        {
            errors.Add(new(null, SheetName, "NO_LECTURERS", "Enter at least one lecturer code."));
        }
        return new(hash, rows, errors);
    }
}
