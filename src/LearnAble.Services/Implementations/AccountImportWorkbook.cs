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
    public const int MaxBytes = 5 * 1024 * 1024;
    private static readonly Dictionary<string, string[]> Headers = new()
    {
        ["Student"] = new[] { "UserCode", "FullName", "Email", "MajorCode", "CurriculumCode", "IntakeYear", "DateOfBirth", "Gender", "Phone" },
        ["Lecturer"] = new[] { "UserCode", "FullName", "Email", "DepartmentCode", "AcademicRank", "OfficeRoom", "HireDate", "DateOfBirth", "Gender", "Phone" },
        ["Examiner"] = new[] { "UserCode", "FullName", "Email", "DateOfBirth", "Gender", "Phone" }
    };
    public static string Sheet(string role) => role switch { "Student" => "Students", "Lecturer" => "Lecturers", "Examiner" => "Examiners", _ => throw Error("INVALID_ROLE", "Choose Student, Lecturer or Examiner.") };
    private static AccountImportException Error(string code, string message) => new(AccountImportErrorKind.InvalidRequest, code, message);
    public static List<AccountImportInputRow> Parse(string role, byte[] bytes)
    {
        var expectedSheet = Sheet(role);
        if (bytes.Length > MaxBytes) { throw Error("FILE_TOO_LARGE", "Maximum upload size is 5 MB."); }
        try
        {
            InspectZip(bytes);
            using var workbook = new XLWorkbook(new MemoryStream(bytes));
            if (workbook.Worksheets.Count > 6 || !workbook.TryGetWorksheet(expectedSheet, out var sheet)) { throw Error("INVALID_TEMPLATE", "The matching account sheet is required."); }
            var allowed = new[] { "Instructions", "Field Guide", "Reference Data", "Students", "Lecturers", "Examiners" };
            foreach (var other in workbook.Worksheets)
            {
                if (!allowed.Contains(other.Name)) { throw Error("UNEXPECTED_SHEET", "Remove unsupported sheets from the workbook."); }
                if (other.Name != expectedSheet && other.Name is "Students" or "Lecturers" or "Examiners" && other.RowsUsed(XLCellsUsedOptions.Contents).Any(row => row.RowNumber() > 1))
                {
                    throw Error("MULTIPLE_ACCOUNT_TYPES", "Fill only the account sheet selected for this batch.");
                }
            }
            var headers = Headers[role];
            if (sheet.MergedRanges.Any() || sheet.Row(1).LastCellUsed(XLCellsUsedOptions.Contents)?.Address.ColumnNumber != headers.Length ||
                headers.Where((header, index) => sheet.Cell(1, index + 1).GetString() != header).Any())
            {
                throw Error("INVALID_HEADERS", "Use the exact template headers in row 1, without merged cells or added columns.");
            }
            var result = new List<AccountImportInputRow>();
            foreach (var row in sheet.RowsUsed(XLCellsUsedOptions.Contents).Where(row => row.RowNumber() > 1))
            {

                if (row.LastCellUsed(XLCellsUsedOptions.Contents)?.Address.ColumnNumber > headers.Length) { throw Error("EXTRA_COLUMNS", "Unexpected data outside the template columns."); }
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
        if (zip.Entries.Count > 200 || zip.Entries.Sum(entry => entry.Length) > 20 * 1024 * 1024 || !zip.Entries.Any(entry => entry.FullName == "xl/workbook.xml"))
        {
            throw Error("INVALID_WORKBOOK", "The workbook is invalid or expands beyond safe limits.");
        }
        var cells = 0;
        foreach (var entry in zip.Entries)
        {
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
                if (reader.LocalName == "Relationship" && reader.GetAttribute("TargetMode") == "External") { throw Error("EXTERNAL_LINKS_NOT_ALLOWED", "External workbook relationships are not supported."); }
            }
        }
    }
    public static AccountImportFile Template(string role, AccountImportReferences references)
    {
        using var book = new XLWorkbook();
        var instructions = book.AddWorksheet("Instructions");
        instructions.Cell(1, 1).SetValue("LEARNABLE | ACCOUNT IMPORT v1");
        instructions.Cell(3, 1).SetValue("Fill only the selected account sheet. Row 1 must remain unchanged. Maximum 1,000 data rows, 5 MB. No formulas or passwords.");
        instructions.Cell(4, 1).SetValue("Dates: yyyy-mm-dd. Account codes and phone numbers: Text. Required: UserCode, FullName, Email; Students also require MajorCode, CurriculumCode, IntakeYear.");
        instructions.Cell(5, 1).SetValue("The server validates all reference codes, permissions and uniqueness. This reference sheet is advisory and cannot grant access.");
        instructions.Cell(6, 1).SetValue("Preview first, then confirm the valid batch. Temporary credentials are available through a separate one-time download after commit.");
        instructions.Cell(7, 1).SetValue("Student photos: optionally upload a photos ZIP alongside Excel. Name each JPEG/PNG after UserCode, for example SE180001.jpg. Missing photos are allowed; duplicate or unmatched photo names must be corrected. ZIP: 50 MB, 1000 photos, 5 MB/photo, 200 MB expanded.");
        instructions.Cell(7, 1).Style.Alignment.WrapText = true; instructions.Row(7).Height = 60;
        instructions.Column(1).Width = 110; instructions.Rows(3, 6).Style.Alignment.WrapText = true; instructions.Rows(3, 6).Height = 36;
        var sheet = book.AddWorksheet(Sheet(role));
        var headers = Headers[role];
        for (var index = 0; index < headers.Length; index++)
        {
            var header = headers[index]; sheet.Cell(1, index + 1).SetValue(header); sheet.Column(index + 1).Width = 24;
            sheet.Range(2, index + 1, MaxRows + 1, index + 1).Style.NumberFormat.Format = header == "IntakeYear" ? "0" : "@";
            sheet.Cell(1, index + 1).Style.Fill.BackgroundColor = XLColor.FromHtml(index < 3 || role == "Student" && index < 6 ? "#17324D" : "#64748B");
            sheet.Cell(1, index + 1).Style.Font.FontColor = XLColor.White;
        }
        sheet.SheetView.FreezeRows(1); sheet.SheetView.FreezeColumns(2); sheet.Row(1).Height = 28;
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
    public static AccountImportFile Credentials(Guid batchId, IReadOnlyList<AccountImportCredential> credentials)
    {
        using var book = new XLWorkbook(); var sheet = book.AddWorksheet("Temporary Credentials");
        sheet.Cell(1, 1).SetValue("CONFIDENTIAL | Give each account only to its owner. Password change is required on first login.");
        sheet.Range(1, 1, 2, 3).Merge().Style.Alignment.WrapText = true;
        sheet.Cell(4, 1).SetValue("User code"); sheet.Cell(4, 2).SetValue("Email"); sheet.Cell(4, 3).SetValue("Temporary password");
        for (var i = 0; i < credentials.Count; i++)
        {
            sheet.Cell(i + 5, 1).SetValue(credentials[i].UserCode); sheet.Cell(i + 5, 2).SetValue(credentials[i].Email); sheet.Cell(i + 5, 3).SetValue(credentials[i].TemporaryPassword);
        }
        sheet.Columns(1, 3).Width = 38; sheet.SheetView.FreezeRows(4);
        return File(book, $"LearnAble_Account_Import_{batchId:N}_Credentials_CONFIDENTIAL.xlsx");
    }
    private static AccountImportFile File(XLWorkbook book, string name)
    {
        using var stream = new MemoryStream(); book.SaveAs(stream);
        return new(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
    }
}
