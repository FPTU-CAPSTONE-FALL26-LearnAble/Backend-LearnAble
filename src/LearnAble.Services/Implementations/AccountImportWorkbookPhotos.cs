using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Settings;

namespace LearnAble.BE.Services.Implementations;

public static class AccountImportWorkbookPhotos
{
    private static AccountImportException Invalid(string code, string message) => new(AccountImportErrorKind.InvalidRequest, code, message);

    // Parse is called first to validate archive limits, relationships and account headers.
    public static async Task<Dictionary<int, NormalizedQuestionImage>> ReadAsync(byte[] bytes, string role,
        IReadOnlyList<AccountImportInputRow> rows, bool hasPhotosZip, CancellationToken ct)
    {
        try { return await ReadCoreAsync(bytes, role, rows, hasPhotosZip, ct); }
        catch (AccountImportException) { throw; }
        catch (Exception error) when (error is InvalidDataException or XmlException or ArgumentException or FormatException or IOException or InvalidOperationException or NotSupportedException)
        { throw Invalid("INVALID_WORKBOOK", "Embedded photo data is invalid or unsupported."); }
    }

    private static async Task<Dictionary<int, NormalizedQuestionImage>> ReadCoreAsync(byte[] bytes, string role,
        IReadOnlyList<AccountImportInputRow> rows, bool hasPhotosZip, CancellationToken ct)
    {
        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        var result = new Dictionary<int, NormalizedQuestionImage>();
        var byRow = rows.ToDictionary(row => row.RowNumber);
        var occupied = new HashSet<int>();
        var sheetName = AccountImportWorkbook.Sheet(role);
        var column = AccountImportWorkbook.PhotoColumn(role) - 1; // DrawingML anchors are zero-based.
        var workbook = Read(zip, "xl/workbook.xml");
        var workbookLinks = Relationships(zip, "xl/workbook.xml");
        var sharedStrings = zip.GetEntry("xl/sharedStrings.xml") is null ? Array.Empty<string>() :
            Read(zip, "xl/sharedStrings.xml").Root!.Elements().Select(item => string.Concat(item.Descendants().Where(e => e.Name.LocalName == "t").Select(e => e.Value))).ToArray();
        var pictures = 0;
        long total = 0;
        foreach (var sheet in workbook.Descendants().Where(e => e.Name.LocalName == "sheet"))
        {
            ct.ThrowIfCancellationRequested();
            var id = RelationshipId(sheet);
            var part = Resolve("xl/workbook.xml", Target(workbookLinks, id));
            var document = Read(zip, part);
            var sheetLinks = Relationships(zip, part);
            foreach (var drawing in document.Descendants().Where(e => e.Name.LocalName == "drawing"))
            {
                var drawingPart = Resolve(part, Target(sheetLinks, RelationshipId(drawing)));
                var drawingXml = Read(zip, drawingPart);
                var imageLinks = Relationships(zip, drawingPart);
                foreach (var picture in drawingXml.Descendants().Where(e => e.Name.LocalName == "pic"))
                {
                    ct.ThrowIfCancellationRequested();
                    if (++pictures > AccountImportWorkbook.MaxRows) { throw Invalid("TOO_MANY_PHOTOS", "Use at most 1000 embedded photos."); }
                    if (hasPhotosZip) { throw Invalid("PHOTO_SOURCE_CONFLICT", "Choose embedded Excel photos or PhotosZip, not both."); }
                    if ((string?)sheet.Attribute("name") != sheetName) { throw Invalid("PHOTO_WRONG_SHEET", "Place embedded photos only in the selected account sheet."); }
                    var anchor = picture.Parent;
                    var from = anchor?.Elements().SingleOrDefault(e => e.Name.LocalName == "from");
                    if (anchor?.Name.LocalName is not ("oneCellAnchor" or "twoCellAnchor") || from is null ||
                        !int.TryParse(from.Elements().FirstOrDefault(e => e.Name.LocalName == "row")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var zeroRow) ||
                        !int.TryParse(from.Elements().FirstOrDefault(e => e.Name.LocalName == "col")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var zeroColumn) ||
                        zeroRow is < 1 or >= 1048576 || !byRow.TryGetValue(zeroRow + 1, out var row))
                    { throw Invalid("UNMATCHED_PHOTO", "Each photo must be anchored at the Photo cell of a nonempty account row."); }
                    if (!occupied.Add(row.RowNumber))
                    {
                        row.Errors.Add(new("Photo", "DUPLICATE_PHOTO")); result.Remove(row.RowNumber); continue;
                    }
                    if (zeroColumn != column)
                    { row.Errors.Add(new("Photo", "INVALID_PHOTO_ANCHOR")); continue; }
                    var header = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "c" && (string?)e.Attribute("r") == CellColumn(column + 1) + "1");
                    // The account parser accepts old templates; an image still requires the explicit Photo header.
                    if (header is null || CellText(header, sharedStrings) != "Photo") { row.Errors.Add(new("Photo", "PHOTO_COLUMN_REQUIRED")); continue; }
                    var blip = picture.Descendants().SingleOrDefault(e => e.Name.LocalName == "blip");
                    var embed = blip?.Attributes().SingleOrDefault(a => a.Name.LocalName == "embed")?.Value;
                    if (string.IsNullOrEmpty(embed)) { row.Errors.Add(new("Photo", "INVALID_PHOTO")); continue; }
                    var imagePart = Resolve(drawingPart, Target(imageLinks, embed));
                    var entry = zip.GetEntry(imagePart) ?? throw Invalid("INVALID_WORKBOOK", "An embedded photo part is missing.");
                    if (!imagePart.StartsWith("xl/media/", StringComparison.Ordinal) || entry.Length > 5 * 1024 * 1024)
                    { row.Errors.Add(new("Photo", "INVALID_PHOTO")); continue; }
                    try
                    {
                        using var input = entry.Open();
                        var image = await AccountImportPhotoArchive.ImageAsync(Path.GetFileName(imagePart), input, ct);
                        total += image.Content.LongLength;
                        if (total > UserPhotoSettings.MaximumExpandedBytes)
                        { throw Invalid("PHOTOS_EXPANDED_TOO_LARGE", "Normalized photos exceed 200 MB."); }
                        result.Add(row.RowNumber, image);
                    }
                    catch (QuestionImageException error) { row.Errors.Add(new("Photo", error.Code)); }
                    catch (AccountImportException error) when (error.Code != "PHOTOS_EXPANDED_TOO_LARGE") { row.Errors.Add(new("Photo", error.Code)); }
                }
            }
        }
        return result;
    }

    private static string CellColumn(int value)
    {
        var name = "";
        while (value > 0) { value--; name = (char)('A' + value % 26) + name; value /= 26; }
        return name;
    }
    private static string CellText(XElement cell, string[] sharedStrings)
    {
        if ((string?)cell.Attribute("t") != "s")
        { return string.Concat(cell.Descendants().Where(e => e.Name.LocalName == "t").Select(e => e.Value)); }
        var value = cell.Elements().FirstOrDefault(e => e.Name.LocalName == "v")?.Value;
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index >= 0 && index < sharedStrings.Length ? sharedStrings[index] : "";
    }
    private static string RelationshipId(XElement element) => element.Attributes().FirstOrDefault(a =>
        a.Name.LocalName == "id" && a.Name.NamespaceName.Contains("relationships", StringComparison.Ordinal))?.Value
        ?? throw Invalid("INVALID_WORKBOOK", "A workbook relationship is missing.");

    private static XDocument Read(ZipArchive zip, string name)
    {
        var entry = zip.GetEntry(name) ?? throw Invalid("INVALID_WORKBOOK", "A workbook part is missing.");
        using var input = entry.Open();
        using var xml = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XDocument.Load(xml);
    }
    private static Dictionary<string, string> Relationships(ZipArchive zip, string part)
    {
        var slash = part.LastIndexOf('/');
        var path = part[..(slash + 1)] + "_rels/" + part[(slash + 1)..] + ".rels";
        if (zip.GetEntry(path) is null) { return new(); }
        var result = new Dictionary<string, string>();
        foreach (var link in Read(zip, path).Root!.Elements())
        {
            // External hyperlink metadata is permitted by Parse but is never followed here.
            if ((string?)link.Attribute("TargetMode") == "External") { continue; }
            var id = (string?)link.Attribute("Id"); var target = (string?)link.Attribute("Target");
            if (id is null || target is null || !result.TryAdd(id, target)) { throw Invalid("INVALID_WORKBOOK", "Invalid workbook relationships."); }
        }
        return result;
    }
    private static string Target(Dictionary<string, string> links, string id) => links.GetValueOrDefault(id)
        ?? throw Invalid("INVALID_WORKBOOK", "An internal workbook relationship is missing.");
    private static string Resolve(string part, string target)
    {
        if (target.IndexOfAny(new[] { ':', '\\', '?', '#' }) >= 0 ||
            !Uri.TryCreate(new Uri("https://workbook.invalid/" + part), target, out var uri) || uri.Host != "workbook.invalid")
        { throw Invalid("INVALID_WORKBOOK", "Invalid internal workbook target."); }
        return Uri.UnescapeDataString(uri.AbsolutePath).TrimStart('/');
    }
}
