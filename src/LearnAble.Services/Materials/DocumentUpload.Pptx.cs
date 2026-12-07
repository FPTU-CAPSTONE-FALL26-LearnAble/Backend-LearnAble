using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace LearnAble.BE.Services.Materials;

public sealed partial record DocumentUpload
{
    private static string ReadPptx(byte[] bytes, List<string> pageTexts, CancellationToken ct)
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
            var page = ReadPart(Uri.UnescapeDataString(uri.AbsolutePath).TrimStart('/'));
            if (page.Root?.Name != presentation + "sld") { throw new InvalidDataException(); }
            var pageText = new StringBuilder();
            foreach (var paragraph in page.Descendants(drawing + "p"))
            {
                foreach (var run in paragraph.Descendants(drawing + "t")) { AppendBounded(pageText, run.Value); }
                AppendBounded(pageText, "\n");
            }
            if (pageText.Length > 100000) { throw new InvalidDataException(); }
            pageTexts.Add(pageText.ToString());
            AppendBounded(result, pageText.ToString());
            AppendBounded(result, "\n");
        }
        return result.ToString();
    }
}
