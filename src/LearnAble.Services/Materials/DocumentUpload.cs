using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Exceptions;
using System.Diagnostics;
using UglyToad.PdfPig;

namespace LearnAble.BE.Services.Materials;

public sealed partial record DocumentUpload(byte[] Bytes, string FileName, string Extension, string MimeType,
    MaterialType Type, string FileHash, string? TextHash, int? PageCount)
{
    public IReadOnlyList<string> Pages { get; init; } = Array.Empty<string>();
    public bool UsedOcr { get; init; }
    public const long MaxBytes = 20 * 1024 * 1024;
    public const long MaxRequestBytes = MaxBytes + 1024 * 1024;
    private const int MaxText = 2_000_000;

    public static async Task<DocumentUpload> ReadAsync(string fileName, Stream input, CancellationToken ct, IPdfPageOcr? ocr = null, IImageOcr? imageOcr = null)
    {
        var name = Path.GetFileName(fileName.Replace('\\', '/')).Normalize(NormalizationForm.FormC);
        var ext = Path.GetExtension(name).ToLowerInvariant();
        if (name.Length is 0 or > 255 || name.Any(char.IsControl) || ext is not (".pdf" or ".doc" or ".docx" or ".pptx"))
            throw new InvalidRequestException("Only PDF, DOC, DOCX and PPTX files with a valid filename are supported.");
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(chunk, ct)) != 0)
        {
            if (buffer.Length + read > MaxBytes) throw new InvalidRequestException("Document exceeds the 20 MB limit.");
            buffer.Write(chunk, 0, read);
        }
        var bytes = buffer.ToArray();
        if (bytes.Length == 0) throw new InvalidRequestException("Document is empty.");
        string text;
        int? pages = null;
        var pageTexts = new List<string>();
        var usedOcr = false;
        using var processing = CancellationTokenSource.CreateLinkedTokenSource(ct);
        processing.CancelAfter(TimeSpan.FromSeconds(120));
        try
        {
            switch (ext)
            {
                case ".pdf":
                    if (!bytes.AsSpan().StartsWith("%PDF-"u8)) throw new InvalidDataException();
                    using (var pdf = PdfDocument.Open(bytes, new ParsingOptions { UseLenientParsing = false }))
                    {
                        if (pdf.IsEncrypted) throw new InvalidDataException();
                        pages = pdf.NumberOfPages;
                        if (pages is < 1 or > 1000) throw new InvalidDataException();
                        var builder = new StringBuilder();
                        foreach (var page in pdf.GetPages())
                        {
                            ct.ThrowIfCancellationRequested();
                            if (page.Text.Length > 100000) throw new InvalidDataException();
                            var pageText = page.Text;
                            if (ocr is not null && (string.IsNullOrWhiteSpace(pageText) || page.NumberOfImages > 0))
                            {
                                var recognized = await ocr.ReadPageAsync(bytes, page.Number, processing.Token);
                                usedOcr = true;
                                // Use whole-page OCR instead of appending duplicate text-layer content.
                                if (!string.IsNullOrWhiteSpace(recognized)) { pageText = recognized; }
                            }
                            pageTexts.Add(pageText);
                            AppendBounded(builder, pageText);
                            AppendBounded(builder, "\n");
                        }
                        text = builder.ToString();
                    }
                    break;
                case ".pptx":
                    (text, usedOcr) = await ReadPptxAsync(bytes, pageTexts, processing.Token, imageOcr);
                    pages = pageTexts.Count;
                    break;
                case ".docx": text = ReadDocx(bytes, ct); break;
                default:
                    if (!bytes.AsSpan().StartsWith(new byte[] { 0xd0, 0xcf, 0x11, 0xe0, 0xa1, 0xb1, 0x1a, 0xe1 })) throw new InvalidDataException();
                    text = await ReadLegacyDocAsync(bytes, ct);
                    break;
            }
            // Controls used for Word paragraphs/cells are whitespace too. Case is significant.
            var normalized = Regex.Replace(text.Normalize(NormalizationForm.FormC), @"[\s\x00-\x1f]+", " ", RegexOptions.None, TimeSpan.FromSeconds(2)).Trim();
            return new(bytes, name, ext, ext switch
            {
                ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                ".pdf" => "application/pdf", ".doc" => "application/msword",
                _ => "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
            }, ext switch { ".pdf" => MaterialType.PDF, ".doc" => MaterialType.DOC, ".pptx" => MaterialType.PPTX, _ => MaterialType.DOCX },
                Hash(bytes), normalized.Length == 0 ? null : Hash(Encoding.UTF8.GetBytes(normalized)), pages) { Pages = pageTexts, UsedOcr = usedOcr };
        }
        catch (InvalidRequestException) { throw; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new InvalidRequestException("Document OCR timed out. Split the document into smaller files and retry."); }
        catch (DocumentParserUnavailableException) { throw; }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        { throw new InvalidRequestException("Document is invalid, encrypted, unsupported, or exceeds parser limits (1000 PDF pages / 2 million text characters / 80 MB expanded Office document)."); }
    }

    private static async Task<string> ReadLegacyDocAsync(byte[] bytes, CancellationToken ct)
    {
        // antiword runs without a shell, never executes Office macros, and is included in our Docker image.
        var path = Path.Combine(Path.GetTempPath(), $"learnable-{Guid.NewGuid():N}.doc");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            await File.WriteAllBytesAsync(path, bytes, timeout.Token);
            using var process = new Process { StartInfo = new ProcessStartInfo("antiword")
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
                StandardOutputEncoding = Encoding.UTF8
            } };
            process.StartInfo.ArgumentList.Add("-m");
            process.StartInfo.ArgumentList.Add("UTF-8.txt");
            process.StartInfo.ArgumentList.Add(path);
            try { process.Start(); }
            catch (System.ComponentModel.Win32Exception)
            { throw new DocumentParserUnavailableException(); }
            try
            {
                var errors = process.StandardError.ReadToEndAsync(timeout.Token);
                var output = new StringBuilder();
                var chars = new char[4096];
                int n;
                while ((n = await process.StandardOutput.ReadAsync(chars.AsMemory(), timeout.Token)) != 0)
                    AppendBounded(output, new string(chars, 0, n));
                await process.WaitForExitAsync(timeout.Token);
                await errors;
                if (process.ExitCode != 0) throw new InvalidDataException();
                return output.ToString();
            }
            finally { if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(CancellationToken.None); } }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new InvalidDataException("DOC parser exceeded its time limit."); }
        finally { File.Delete(path); }
    }

    private static string ReadDocx(byte[] bytes, CancellationToken ct)
    {
        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        if (zip.Entries.Select(e => e.FullName).Distinct(StringComparer.Ordinal).Count() != zip.Entries.Count
            || zip.Entries.Count > 2000 || zip.Entries.Sum(e => e.Length) > 80L * 1024 * 1024
            || zip.Entries.Any(e => e.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException();
        XDocument ReadPart(string path)
        {
            using var stream = (zip.GetEntry(path) ?? throw new InvalidDataException()).Open();
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 2_000_000 });
            return XDocument.Load(reader);
        }
        var contentTypes = ReadPart("[Content_Types].xml");
        XNamespace types = "http://schemas.openxmlformats.org/package/2006/content-types";
        if (contentTypes.Root?.Name != types + "Types" || !contentTypes.Root.Elements(types + "Override").Any(e =>
            (string?)e.Attribute("PartName") == "/word/document.xml" &&
            (string?)e.Attribute("ContentType") == "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"))
            throw new InvalidDataException();
        XNamespace rels = "http://schemas.openxmlformats.org/package/2006/relationships";
        var relationships = ReadPart("_rels/.rels");
        if (relationships.Root?.Name != rels + "Relationships" || !relationships.Root.Elements(rels + "Relationship").Any(e =>
            (string?)e.Attribute("Type") == "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" &&
            (string?)e.Attribute("Target") is "word/document.xml" or "/word/document.xml" &&
            (string?)e.Attribute("TargetMode") != "External")) throw new InvalidDataException();
        var document = zip.GetEntry("word/document.xml") ?? throw new InvalidDataException();
        var result = new StringBuilder();
        // Read every Word XML part to include headers, footnotes, endnotes and tables.
        foreach (var entry in zip.Entries.OrderBy(e => e.FullName, StringComparer.Ordinal).Where(e => e.FullName.StartsWith("word/", StringComparison.Ordinal)
                     && e.FullName.EndsWith(".xml", StringComparison.Ordinal)))
        {
            ct.ThrowIfCancellationRequested();
            using var stream = entry.Open();
            using var xml = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                MaxCharactersInDocument = 80L * 1024 * 1024, IgnoreComments = true
            });
            var isMain = entry == document;
            var rootSeen = false;
            while (xml.Read())
            {
                if (xml.NodeType == XmlNodeType.Element && !rootSeen)
                {
                    if (isMain && (xml.LocalName != "document" || xml.NamespaceURI != "http://schemas.openxmlformats.org/wordprocessingml/2006/main"))
                        throw new InvalidDataException();
                    rootSeen = true;
                }
                if (xml.NamespaceURI != "http://schemas.openxmlformats.org/wordprocessingml/2006/main") continue;
                if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "t")
                {
                    using var subtree = xml.ReadSubtree();
                    subtree.Read();
                    AppendBounded(result, subtree.ReadElementContentAsString());
                }
                else if ((xml.NodeType == XmlNodeType.EndElement && xml.LocalName == "p")
                         || (xml.NodeType == XmlNodeType.Element && xml.LocalName is "tab" or "br")) AppendBounded(result, "\n");
            }
            if (isMain && !rootSeen) throw new InvalidDataException();
        }
        return result.ToString();
    }

    private static void AppendBounded(StringBuilder target, string value)
    {
        if (target.Length + value.Length > MaxText) throw new InvalidDataException();
        target.Append(value);
    }
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
