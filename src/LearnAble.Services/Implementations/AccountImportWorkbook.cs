using System.Globalization;
using System.IO.Compression;
using System.Xml;
using ClosedXML.Excel;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
namespace LearnAble.BE.Services.Implementations;

public static class AccountImportWorkbook
{
    public const int MaxRows = 1000;
    public const int MaxBytes = 50 * 1024 * 1024;
    internal static int PhotoColumn(string role) => Headers[role].Length + 1;
    private static readonly Dictionary<string, string[]> Headers = new()
    {
        ["Student"] = new[] { "UserCode", "FullName", "Email", "MajorCode", "CurriculumCode", "IntakeYear", "DateOfBirth", "Gender", "Phone" },
        ["Lecturer"] = new[] { "UserCode", "FullName", "Email", "DepartmentCode", "AcademicRank", "OfficeRoom", "HireDate", "DateOfBirth", "Gender", "Phone" },
        ["Examiner"] = new[] { "UserCode", "FullName", "Email", "DateOfBirth", "Gender", "Phone" },
        ["Staff"] = new[] { "UserCode", "FullName", "Email", "DateOfBirth", "Gender", "Phone" }
    };
    public static string Sheet(string role) => role switch { "Student" => "Students", "Lecturer" => "Lecturers", "Examiner" => "Examiners", "Staff" => "Staffs", _ => throw Error("INVALID_ROLE", "Choose Student, Lecturer, Examiner or Staff.") };
    private static AccountImportException Error(string code, string message) => new(AccountImportErrorKind.InvalidRequest, code, message);
    public static List<AccountImportInputRow> Parse(string role, byte[] bytes)
    {
        var expectedSheet = Sheet(role);
        if (bytes.Length > MaxBytes) { throw Error("FILE_TOO_LARGE", "Maximum upload size is 50 MB."); }
        try
        {
            InspectZip(bytes);
            using var workbook = new XLWorkbook(new MemoryStream(bytes));
            if (workbook.Worksheets.Count > 6 || !workbook.TryGetWorksheet(expectedSheet, out var sheet)) { throw Error("INVALID_TEMPLATE", "The matching account sheet is required."); }
            var allowed = new[] { "Instructions", "Field Guide", "Reference Data", "Students", "Lecturers", "Examiners", "Staffs" };
            foreach (var other in workbook.Worksheets)
            {
                if (!allowed.Contains(other.Name)) { throw Error("UNEXPECTED_SHEET", "Remove unsupported sheets from the workbook."); }
                if (other.Name != expectedSheet && (other.Name is "Students" or "Lecturers" or "Examiners" or "Staffs") && other.RowsUsed(XLCellsUsedOptions.Contents).Any(row => row.RowNumber() > 1))
                {
                    throw Error("MULTIPLE_ACCOUNT_TYPES", "Fill only the account sheet selected for this batch.");
                }
            }
            var headers = Headers[role];
            var lastHeader = sheet.Row(1).LastCellUsed(XLCellsUsedOptions.Contents)?.Address.ColumnNumber;
            var hasPhoto = lastHeader == headers.Length + 1 && sheet.Cell(1, headers.Length + 1).GetString() == "Photo";
            if (sheet.MergedRanges.Any() || !(lastHeader == headers.Length || hasPhoto) ||
                headers.Where((header, index) => sheet.Cell(1, index + 1).GetString() != header).Any())
            {
                throw Error("INVALID_HEADERS", "Use the exact template headers in row 1, without merged cells or added columns.");
            }
            var result = new List<AccountImportInputRow>();
            foreach (var row in sheet.RowsUsed(XLCellsUsedOptions.Contents).Where(row => row.RowNumber() > 1))
            {

                if (row.LastCellUsed(XLCellsUsedOptions.Contents)?.Address.ColumnNumber > headers.Length + (hasPhoto ? 1 : 0)) { throw Error("EXTRA_COLUMNS", "Unexpected data outside the template columns."); }
                var values = new Dictionary<string, string>();
                var errors = new List<AccountImportError>();
                for (var index = 0; index < headers.Length; index++)
                {
                    var field = headers[index]; var cell = row.Cell(index + 1); var value = "";
                    if (!cell.IsEmpty())
                    {
                        if (cell.DataType == XLDataType.DateTime && field is "DateOfBirth" or "HireDate") { value = cell.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
                        else if (cell.DataType == XLDataType.Text) { value = cell.GetString().Trim(); }
                        else if (field == "IntakeYear" && cell.DataType == XLDataType.Number && cell.GetDouble() == Math.Truncate(cell.GetDouble())) { value = cell.GetDouble().ToString("0", CultureInfo.InvariantCulture); }
                        else { errors.Add(new(field, "INVALID_CELL_TYPE")); }
                    }
                    if (value.Length > 512) { errors.Add(new(field, "VALUE_TOO_LONG")); value = value[..512]; }
                    values[field] = field == "Email" ? value.ToLowerInvariant() : value;
                }
                if (hasPhoto && !row.Cell(headers.Length + 1).IsEmpty()) { errors.Add(new("Photo", "PHOTO_MUST_BE_EMBEDDED")); }
                if (values.Values.All(string.IsNullOrWhiteSpace) && errors.Count == 0) { continue; }
                if (result.Count >= MaxRows) { throw Error("TOO_MANY_ROWS", "Maximum import size is 1,000 nonempty data rows."); }
                result.Add(new(row.RowNumber(), values, errors));
            }
            if (result.Count == 0) { throw Error("EMPTY_IMPORT", "No account rows were supplied."); }
            return result;
        }
        catch (AccountImportException) { throw; }
        catch (Exception exception) when (exception is InvalidDataException or XmlException or ArgumentException or FormatException or IOException or InvalidOperationException or NotSupportedException or DocumentFormat.OpenXml.Packaging.OpenXmlPackageException)
        {
            throw Error("INVALID_WORKBOOK", "Upload a valid, unencrypted .xlsx workbook.");
        }
    }
    private static void InspectZip(byte[] bytes)
    {
        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        if (zip.Entries.Count > 4000 || zip.Entries.Sum(entry => entry.Length) > Settings.UserPhotoSettings.MaximumExpandedBytes ||
            zip.Entries.Where(entry => !entry.FullName.StartsWith("xl/media/", StringComparison.Ordinal)).Sum(entry => entry.Length) > 20 * 1024 * 1024 ||
            zip.Entries.Count(entry => entry.FullName.StartsWith("xl/media/", StringComparison.Ordinal)) > MaxRows ||
            !zip.Entries.Any(entry => entry.FullName == "xl/workbook.xml"))
        {
            throw Error("INVALID_WORKBOOK", "The workbook is invalid or expands beyond safe limits.");
        }
        var cells = 0;
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in zip.Entries)
        {
            if (!paths.Add(entry.FullName) || entry.FullName.Contains('\\') || entry.FullName.StartsWith('/') || entry.FullName.Contains(':') ||
                entry.FullName.Split('/').Any(part => part is "." or ".."))
            { throw Error("INVALID_WORKBOOK", "The workbook contains invalid or duplicate paths."); }
            if (entry.FullName.StartsWith("xl/media/", StringComparison.Ordinal) && entry.Length > 5 * 1024 * 1024)
            { throw Error("PHOTO_TOO_LARGE", "Each embedded photo must not exceed 5 MB."); }
            if (entry.FullName.StartsWith("xl/richData/", StringComparison.OrdinalIgnoreCase) || entry.FullName.Contains("cellimages", StringComparison.OrdinalIgnoreCase))
            { throw Error("UNSUPPORTED_PHOTO_STORAGE", "Use Insert Pictures with an image anchored over the Photo cell; in-cell rich images are not supported."); }
            if (entry.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase) || entry.FullName.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase))
            {
                throw Error("UNSUPPORTED_CONTENT", "Macros and external links are not supported.");
            }
            if (!(entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || entry.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase))) { continue; }
            using var reader = XmlReader.Create(entry.Open(), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element) { continue; }
                if (entry.FullName.StartsWith("xl/worksheets/") && reader.LocalName == "c" && ++cells > 50000) { throw Error("WORKBOOK_TOO_COMPLEX", "Too many cells in the workbook."); }
                if (entry.FullName.StartsWith("xl/worksheets/") && reader.LocalName == "f" && reader.NamespaceURI == "http://schemas.openxmlformats.org/spreadsheetml/2006/main") { throw Error("FORMULAS_NOT_ALLOWED", "Replace formulas with plain input values."); }
                if (reader.LocalName == "Override" && (reader.GetAttribute("ContentType")?.Contains("macro", StringComparison.OrdinalIgnoreCase) ?? false)) { throw Error("MACROS_NOT_ALLOWED", "Macro-enabled workbooks are not supported."); }
                if (reader.LocalName == "Relationship" && reader.GetAttribute("TargetMode") == "External")
                {
                    // Hyperlinks are metadata only: import reads cell text and never follows the target.
                    var type = reader.GetAttribute("Type");
                    var hyperlink = type is "http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink"
                        or "http://purl.oclc.org/ooxml/officeDocument/relationships/hyperlink";
                    if (!hyperlink || !Uri.TryCreate(reader.GetAttribute("Target"), UriKind.Absolute, out var target) ||
                        target.Scheme is not ("http" or "https" or "mailto"))
                    {
                        throw Error("EXTERNAL_LINKS_NOT_ALLOWED", "Only HTTP, HTTPS and email hyperlinks are supported; external workbook relationships are not allowed.");
                    }
                }
            }
        }
    }
    public static AccountImportFile Template(string role, AccountImportReferences references)
    {
        using var book = new XLWorkbook();
        var instructions = book.AddWorksheet("Instructions");
        instructions.Cell(1, 1).SetValue("LEARNABLE | ACCOUNT IMPORT v2");
        instructions.Cell(3, 1).SetValue("Fill only the selected account sheet. Row 1 must remain unchanged. Maximum 1,000 data rows, 50 MB. No formulas or passwords.");
        instructions.Cell(4, 1).SetValue("Dates: yyyy-mm-dd. Account codes and phone numbers: Text. Required: UserCode, FullName, Email; Students also require MajorCode and CurriculumCode. Leave IntakeYear blank to use the selected curriculum's intake year.");
        instructions.Cell(5, 1).SetValue("The server validates all reference codes, permissions and uniqueness. This reference sheet is advisory and cannot grant access.");
        instructions.Cell(6, 1).SetValue("Preview first, then confirm the valid batch. Generated passwords are delivered by email after commit; passwords are never included in result files.");
        instructions.Cell(7, 1).SetValue("Photos (all roles): optional JPEG/PNG, one per row. Insert Pictures over cells, anchor the top-left corner at that row's Photo cell, and fit the picture inside the cell. Do not use in-cell images, IMAGE formulas or paths. Alternatively upload a ZIP named by UserCode (e.g. USER001.jpg), without embedded pictures. Limits: 50 MB/file, 1000 photos, 5 MB/photo, 200 MB expanded/normalized. Missing photos are allowed.");
        instructions.Cell(7, 1).Style.Alignment.WrapText = true; instructions.Row(7).Height = 105;
        instructions.Column(1).Width = 110; instructions.Rows(3, 6).Style.Alignment.WrapText = true; instructions.Rows(3, 6).Height = 36;
        var sheet = book.AddWorksheet(Sheet(role));
        var headers = Headers[role].Append("Photo").ToArray();
        for (var index = 0; index < headers.Length; index++)
        {
            var header = headers[index]; sheet.Cell(1, index + 1).SetValue(header); sheet.Column(index + 1).Width = 24;
            sheet.Range(2, index + 1, MaxRows + 1, index + 1).Style.NumberFormat.Format = header == "IntakeYear" ? "0" : "@";
            sheet.Cell(1, index + 1).Style.Fill.BackgroundColor = XLColor.FromHtml(index < 3 || role == "Student" && index < 6 ? "#17324D" : "#64748B");
            sheet.Cell(1, index + 1).Style.Font.FontColor = XLColor.White;
        }
        sheet.SheetView.FreezeRows(1); sheet.SheetView.FreezeColumns(2); sheet.Row(1).Height = 28;
        sheet.Rows(2, MaxRows + 1).Height = 60;
        var reference = book.AddWorksheet("Reference Data");
        reference.Cell(1, 1).SetValue("MajorCode"); reference.Cell(1, 3).SetValue("CurriculumCode"); reference.Cell(1, 4).SetValue("MajorCode"); reference.Cell(1, 5).SetValue("IntakeYear"); reference.Cell(1, 7).SetValue("DepartmentCode");
        for (var i = 0; i < references.Majors.Count; i++) { reference.Cell(i + 2, 1).SetValue(references.Majors[i].Code); }
        for (var i = 0; i < references.Curricula.Count; i++)
        {
            var curriculum = references.Curricula[i]; reference.Cell(i + 2, 3).SetValue(curriculum.Code);
            reference.Cell(i + 2, 4).SetValue(references.Majors.FirstOrDefault(major => major.Id == curriculum.MajorId)?.Code ?? ""); reference.Cell(i + 2, 5).SetValue(curriculum.IntakeYear);
        }
        for (var i = 0; i < references.Departments.Count; i++) { reference.Cell(i + 2, 7).SetValue(references.Departments[i].Code); }
        reference.Columns(1, 7).Width = 25;
        for (var index = 0; index < headers.Length; index++)
        {
            var field = headers[index]; var range = sheet.Range(2, index + 1, MaxRows + 1, index + 1);
            if (field == "Gender") { range.CreateDataValidation().List("\"Male,Female,Other\"", true); }
            if (field == "IntakeYear") { range.CreateDataValidation().WholeNumber.Between(2000, 2100); }
            if (field == "MajorCode" && references.Majors.Count > 0) { range.CreateDataValidation().List(reference.Range(2, 1, references.Majors.Count + 1, 1)); }
            if (field == "CurriculumCode" && references.Curricula.Count > 0) { range.CreateDataValidation().List(reference.Range(2, 3, references.Curricula.Count + 1, 3)); }
            if (field == "DepartmentCode" && references.Departments.Count > 0) { range.CreateDataValidation().List(reference.Range(2, 7, references.Departments.Count + 1, 7)); }
        }
        return File(book, $"LearnAble_{role}_Import_Template_EN.xlsx");
    }
    public static AccountImportFile Results(AccountImportBatchDto batch)
    {
        using var book = new XLWorkbook(); var sheet = book.AddWorksheet("Import Results");
        var headers = new[] { "Excel row", "User code", "Full name", "Email", "Status", "User ID", "Errors" };
        for (var i = 0; i < headers.Length; i++) { sheet.Cell(1, i + 1).SetValue(headers[i]); }
        for (var i = 0; i < batch.Rows.Count; i++)
        {
            var row = batch.Rows[i]; sheet.Cell(i + 2, 1).SetValue(row.RowNumber); sheet.Cell(i + 2, 2).SetValue(row.Values.GetValueOrDefault("UserCode", ""));
            sheet.Cell(i + 2, 3).SetValue(row.Values.GetValueOrDefault("FullName", "")); sheet.Cell(i + 2, 4).SetValue(row.Values.GetValueOrDefault("Email", ""));
            sheet.Cell(i + 2, 5).SetValue(row.Status); sheet.Cell(i + 2, 6).SetValue(row.UserId?.ToString() ?? "");
            sheet.Cell(i + 2, 7).SetValue(string.Join("; ", row.Errors.Select(error => $"{error.Field}: {error.Code}")));
        }
        sheet.Columns(1, 7).Width = 30; sheet.Column(7).Width = 65;
        return File(book, $"LearnAble_Account_Import_{batch.BatchId:N}_Results_EN.xlsx");
    }
    private static AccountImportFile File(XLWorkbook book, string name)
    {
        using var stream = new MemoryStream(); book.SaveAs(stream);
        return new(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
    }
}
