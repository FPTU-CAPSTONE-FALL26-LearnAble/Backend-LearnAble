using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Materials;

public sealed partial record DocumentUpload
{
    private static async Task<(string Text, bool UsedOcr)> ReadPptxAsync(byte[] bytes, List<string> pageTexts, CancellationToken ct, IImageOcr? imageOcr)
    {
        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        if (zip.Entries.Count > 2000 || zip.Entries.Sum(e => e.Length) > 80L * 1024 * 1024 ||
            zip.Entries.Select(e => e.FullName).Distinct(StringComparer.Ordinal).Count() != zip.Entries.Count ||
            zip.Entries.Any(e => e.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidDataException();
        }

        XDocument ReadPart(string path)
        {
            ct.ThrowIfCancellationRequested();
            using var stream = (zip.GetEntry(path) ?? throw new InvalidDataException()).Open();
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxText
            });
            return XDocument.Load(reader);
        }

        const string office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";
        XNamespace relationships = "http://schemas.openxmlformats.org/package/2006/relationships";
        XNamespace types = "http://schemas.openxmlformats.org/package/2006/content-types";
        XNamespace presentation = "http://schemas.openxmlformats.org/presentationml/2006/main";
        XNamespace drawing = "http://schemas.openxmlformats.org/drawingml/2006/main";
        XNamespace reference = office.TrimEnd('/');
        var contentTypes = ReadPart("[Content_Types].xml");
        var roots = ReadPart("_rels/.rels");
        if (contentTypes.Root?.Name != types + "Types" ||
            !contentTypes.Root.Elements(types + "Override").Any(e =>
                (string?)e.Attribute("PartName") == "/ppt/presentation.xml" &&
                (string?)e.Attribute("ContentType") == "application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml") ||
            roots.Root?.Name != relationships + "Relationships" ||
            !roots.Root.Elements(relationships + "Relationship").Any(e =>
                (string?)e.Attribute("Type") == office + "officeDocument" &&
                (string?)e.Attribute("Target") is "ppt/presentation.xml" or "/ppt/presentation.xml" &&
                (string?)e.Attribute("TargetMode") != "External"))
        {
            throw new InvalidDataException();
        }

        var document = ReadPart("ppt/presentation.xml");
        var links = ReadPart("ppt/_rels/presentation.xml.rels");
        if (document.Root?.Name != presentation + "presentation" || links.Root?.Name != relationships + "Relationships")
        {
            throw new InvalidDataException();
        }

        var slides = document.Root.Element(presentation + "sldIdLst")?.Elements(presentation + "sldId").ToArray();
        if (slides is null || slides.Length is < 1 or > 1000) { throw new InvalidDataException(); }
        var result = new StringBuilder();
        var recognizedImages = new Dictionary<string, string>(StringComparer.Ordinal);
        var imageCount = 0;
        var usedOcr = false;
        foreach (var slide in slides)
        {
            ct.ThrowIfCancellationRequested();
            var id = (string?)slide.Attribute(reference + "id") ?? throw new InvalidDataException();
            var link = links.Root.Elements(relationships + "Relationship").Single(e => (string?)e.Attribute("Id") == id);
            if ((string?)link.Attribute("Type") != office + "slide" || (string?)link.Attribute("TargetMode") == "External")
            {
                throw new InvalidDataException();
            }
            var target = (string?)link.Attribute("Target") ?? throw new InvalidDataException();
            var uri = new Uri(new Uri("https://package/ppt/presentation.xml"), target);
            if (uri.Host != "package" || uri.Query.Length != 0 || uri.Fragment.Length != 0) { throw new InvalidDataException(); }
            var slidePath = Uri.UnescapeDataString(uri.AbsolutePath).TrimStart('/');
            var page = ReadPart(slidePath);
            if (page.Root?.Name != presentation + "sld") { throw new InvalidDataException(); }
            var pageText = new StringBuilder();
            // XML shape order retains native text and image text within the same slide boundary.
            foreach (var element in page.Descendants().Where(e => e.Name == drawing + "p" || e.Name == drawing + "blip"))
            {
                ct.ThrowIfCancellationRequested();
                if (element.Name == drawing + "p")
                {
                    foreach (var run in element.Descendants(drawing + "t")) { AppendBounded(pageText, run.Value); }
                }
                else if (imageOcr is not null)
                {
                    if (++imageCount > 200) { throw new InvalidRequestException("PPTX exceeds the 200-image OCR limit. Split the presentation and retry."); }
                    // Linked images are never fetched, even when the relationship points to an internal host.
                    if (element.Attribute(reference + "link") is not null)
                    { throw new InvalidRequestException("PPTX OCR cannot read linked images. Embed the image in the presentation and retry."); }
                    var imageId = (string?)element.Attribute(reference + "embed") ?? throw new InvalidDataException();
                    var slash = slidePath.LastIndexOf('/');
                    var imageLinks = ReadPart(slidePath[..(slash + 1)] + "_rels/" + slidePath[(slash + 1)..] + ".rels");
                    var imageLink = imageLinks.Root?.Elements(relationships + "Relationship").Single(e => (string?)e.Attribute("Id") == imageId)
                        ?? throw new InvalidDataException();
                    if ((string?)imageLink.Attribute("Type") != office + "image" || (string?)imageLink.Attribute("TargetMode") == "External")
                    { throw new InvalidDataException(); }
                    var imageUri = new Uri(new Uri("https://package/" + slidePath), (string?)imageLink.Attribute("Target") ?? throw new InvalidDataException());
                    if (imageUri.Host != "package" || imageUri.Scheme != "https" || imageUri.Query.Length != 0 || imageUri.Fragment.Length != 0)
                    { throw new InvalidDataException(); }
                    var imagePath = Uri.UnescapeDataString(imageUri.AbsolutePath).TrimStart('/');
                    if (!recognizedImages.TryGetValue(imagePath, out var recognized))
                    {
                        var entry = zip.GetEntry(imagePath) ?? throw new InvalidDataException();
                        if (entry.Length > MaxBytes) { throw new InvalidRequestException("PPTX OCR image exceeds the 20 MB limit."); }
                        using var imageStream = entry.Open();
                        using var imageBytes = new MemoryStream();
                        await imageStream.CopyToAsync(imageBytes, ct);
                        recognized = await imageOcr.ReadImageAsync(imageBytes.ToArray(), ct);
                        recognizedImages.Add(imagePath, recognized);
                    }
                    usedOcr = true;
                    AppendBounded(pageText, recognized);
                }
                AppendBounded(pageText, "\n");
            }
            if (pageText.Length > 100000) { throw new InvalidDataException(); }
            pageTexts.Add(pageText.ToString());
            AppendBounded(result, pageText.ToString());
            AppendBounded(result, "\n");
        }
        return (result.ToString(), usedOcr);
    }
}
