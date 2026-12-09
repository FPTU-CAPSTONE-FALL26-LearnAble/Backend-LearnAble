using System.Globalization;
using System.IO.Compression;
using System.Xml;
using ClosedXML.Excel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Curriculums.Import;

public static class CurriculumImportWorkbook
{
    public const int MaximumFileBytes = 5 * 1024 * 1024;
    public const int MaximumRequestBytes = MaximumFileBytes + 1024 * 1024;
    public const int MaximumRows = 1000;
    private const long MaximumExpandedBytes = 50 * 1024 * 1024;

    public static async Task<CurriculumImportResult> ReadAsync(string fileName, Stream input, CancellationToken ct)
    {
        if (!string.Equals(Path.GetExtension(fileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
            throw new InvalidRequestException("Only .xlsx workbooks are supported.");
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaximumFileBytes) throw new InvalidRequestException("Workbook must not exceed 5 MB.");
            buffer.Write(chunk, 0, read);
        }
        try
        {
            buffer.Position = 0;
            Inspect(buffer, ct);
            buffer.Position = 0;
            using var workbook = new XLWorkbook(buffer);
            var errors = new List<CurriculumImportError>();
            var curriculums = new List<CurriculumImportRow>();
            var mappings = new List<CurriculumImportMapping>();
            ReadSheet("Curriculums", ["Code", "Curriculum", "Major code", "Version", "Intake year", "Effective from", "Effective to"], (row, v) =>
            {
                Required(v[0], 30, "Code"); Required(v[1], 200, "Curriculum"); Required(v[2], 30, "Major code"); Required(v[3], 20, "Version");
                if (!short.TryParse(v[4], out var year) || year is < 1900 or > 2100) Error("Intake year", "INVALID_YEAR", "Intake year must be from 1900 to 2100.");
                var from = Date(v[5], "Effective from"); var to = Date(v[6], "Effective to");
                if (from.HasValue && to.HasValue && to <= from) Error("Effective to", "INVALID_DATE_RANGE", "Effective to must be later than effective from.");
                curriculums.Add(new(row, v[0], v[1], v[2], v[3], year, from, to));
                void Error(string column, string code, string message) => errors.Add(new("Curriculums", row, column, code, message));
                void Required(string value, int length, string column) { if (value.Length == 0 || value.Length > length) Error(column, "INVALID_VALUE", $"{column} is required and must not exceed {length} characters."); }
                DateOnly? Date(string value, string column)
                {
                    if (value.Length == 0) return null;
                    if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
                    Error(column, "INVALID_DATE", "Use yyyy-MM-dd or an Excel date cell."); return null;
                }
            });
            ReadSheet("Subject mapping", ["Curriculum code", "Subject code", "Suggested semester"], (row, v) =>
            {
                if (v[0].Length == 0 || v[1].Length == 0) errors.Add(new("Subject mapping", row, "Curriculum code / Subject code", "REQUIRED", "Both codes are required."));
                short? semester = null;
                if (v[2].Length > 0)
                {
                    if (short.TryParse(v[2], out var parsed) && parsed > 0) semester = parsed;
                    else errors.Add(new("Subject mapping", row, "Suggested semester", "INVALID_SEMESTER", "Suggested semester must be a positive integer."));
                }
                mappings.Add(new(row, v[0], v[1], semester));
            });
            if (curriculums.Count == 0) errors.Add(new("Curriculums", 2, "Code", "EMPTY_SHEET", "At least one curriculum is required."));
            return new(errors.Count == 0, curriculums.Count, mappings.Count, curriculums, mappings, errors, []);

            void ReadSheet(string name, string[] headers, Action<int, string[]> parse)
            {
                var sheet = workbook.Worksheets.SingleOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (sheet is null) { errors.Add(new(name, 1, "", "MISSING_SHEET", $"Missing sheet {name}.")); return; }
                var columns = headers.Select(h => sheet.Row(1).CellsUsed().FirstOrDefault(c => c.GetString().Trim().Equals(h, StringComparison.OrdinalIgnoreCase))?.Address.ColumnNumber ?? 0).ToArray();
                if (columns.Contains(0)) { errors.Add(new(name, 1, "", "MISSING_COLUMN", "Missing required columns: " + string.Join(", ", headers.Where((_, i) => columns[i] == 0)))); return; }
                var last = sheet.LastRowUsed(XLCellsUsedOptions.Contents)?.RowNumber() ?? 1;
                if (last > MaximumRows + 1) { errors.Add(new(name, 1, "", "ROW_LIMIT", $"At most {MaximumRows} data rows per sheet are supported.")); return; }
                for (var row = 2; row <= last; row++)
                {
                    ct.ThrowIfCancellationRequested();
                    var cells = columns.Select(c => sheet.Cell(row, c)).ToArray();
                    if (cells.All(c => c.IsEmpty())) continue;
                    if (cells.Any(c => c.HasFormula)) { errors.Add(new(name, row, "", "FORMULA_NOT_ALLOWED", "Use values instead of formulas.")); continue; }
                    parse(row, cells.Select(c => c.DataType == XLDataType.DateTime ? c.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : c.GetString().Trim()).ToArray());
                }
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or XmlException or FormatException or ArgumentException or InvalidOperationException or NotSupportedException or IOException or OverflowException or DocumentFormat.OpenXml.Packaging.OpenXmlPackageException)
        { throw new InvalidRequestException("The workbook is invalid or contains unsupported content."); }
    }

    private static void Inspect(Stream input, CancellationToken ct)
    {
        using var archive = new ZipArchive(input, ZipArchiveMode.Read, true);
        if (archive.Entries.Count > 256 || archive.Entries.Sum(e => e.Length) > MaximumExpandedBytes) throw new InvalidRequestException("Workbook expands beyond the supported limit.");
        foreach (var entry in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();
            if (entry.FullName.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase) ||
                entry.FullName.StartsWith("xl/embeddings/", StringComparison.OrdinalIgnoreCase) ||
                entry.FullName.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) || entry.FullName.Equals("xl/connections.xml", StringComparison.OrdinalIgnoreCase))
                throw new InvalidRequestException("Macros, embedded objects and external workbook connections are not supported.");
            if (!entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) && !entry.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)) continue;
            using var stream = entry.Open();
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaximumExpandedBytes });
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element && reader.GetAttribute("TargetMode") == "External" &&
                    reader.GetAttribute("Type")?.EndsWith("/hyperlink", StringComparison.Ordinal) != true)
                    throw new InvalidRequestException("External workbook relationships are not supported.");
            }
        }
    }
}
