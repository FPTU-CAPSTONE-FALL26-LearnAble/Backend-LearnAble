using System.IO.Compression;
using System.Xml;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Exams.Import;

internal static class ExamImportWorkbookArchive
{
    private const long MaximumExpandedBytes = 64 * 1024 * 1024;
    private static readonly string[] UnsafeRelationships =
    [
        "/vbaProject", "/vbaData", "/control", "/ctrlProp", "/activeXControl", "/activeXControlBinary",
        "/oleObject", "/package", "/externalLink", "/externalLinkPath", "/connections", "/queryTable", "/xlMacrosheet", "/xlIntlMacrosheet"
    ];

    internal static void Inspect(byte[] bytes, CancellationToken cancellationToken)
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
            if (!names.Add(name) || name.Contains("..", StringComparison.Ordinal))
            {
                throw new InvalidRequestException("The workbook contains invalid or duplicate part names.");
            }
            if (IsUnsafePart(name))
            {
                throw new InvalidRequestException("Macros, embedded objects and external connections are not supported.");
            }
            if (name.StartsWith("xl/drawings/", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidRequestException("Images and drawings are not supported.");
            }
            if (name.EndsWith("/", StringComparison.Ordinal))
            {
                continue;
            }
            // Excel can save ordinary printer settings as binary parts; these are not VBA.
            if (name.StartsWith("xl/printerSettings/", StringComparison.OrdinalIgnoreCase) &&
                name.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
            {
                using var printerSettings = entry.Open();
                using var boundedSettings = new ArchiveReadStream(printerSettings, budget);
                var buffer = new byte[8192];
                while (boundedSettings.Read(buffer, 0, buffer.Length) != 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
                continue;
            }
            if (!name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) &&
                !name.EndsWith(".rels", StringComparison.OrdinalIgnoreCase) &&
                !name.EndsWith(".psmdcp", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidRequestException("The workbook contains an unsupported part.");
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
                    // A macro-capable workbook declaration, codeName or extension namespace is
                    // metadata, not proof of VBA. Reject the actual unsafe part types instead.
                    if (name.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase) &&
                        IsUnsafeContentType(reader.GetAttribute("ContentType")))
                    {
                        throw new InvalidRequestException("Macros, embedded objects and external connections are not supported.");
                    }
                    if (name.EndsWith(".rels", StringComparison.OrdinalIgnoreCase) && reader.LocalName == "Relationship" &&
                        (string.Equals(reader.GetAttribute("TargetMode"), "External", StringComparison.OrdinalIgnoreCase) ||
                         IsUnsafeRelationship(reader.GetAttribute("Type"))))
                    {
                        throw new InvalidRequestException("Macros, embedded objects and external connections are not supported.");
                    }
                }
                if (reader.NodeType == XmlNodeType.Element &&
                    reader.LocalName == "f" && name.StartsWith("xl/worksheets/", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidRequestException("Formulas are not supported.");
                }
            }
        }
    }

    private static bool IsUnsafePart(string name) =>
        name.EndsWith("/vbaProject.bin", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith("/vbaData.xml", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("xl/activeX/", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("xl/ctrlProps/", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("xl/embeddings/", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("xl/queryTables/", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("xl/macrosheets/", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("xl/connections.xml", StringComparison.OrdinalIgnoreCase);

    private static bool IsUnsafeContentType(string? type) => type is not null &&
        (type.Contains("vbaProject", StringComparison.OrdinalIgnoreCase) ||
         type.Contains("vbaData", StringComparison.OrdinalIgnoreCase) ||
         type.Contains("activeX", StringComparison.OrdinalIgnoreCase) ||
         type.Contains("oleObject", StringComparison.OrdinalIgnoreCase) ||
         type.Contains("externalLink", StringComparison.OrdinalIgnoreCase) ||
         type.Contains("connections", StringComparison.OrdinalIgnoreCase) ||
         type.Contains("queryTable", StringComparison.OrdinalIgnoreCase) ||
         type.Contains("macrosheet", StringComparison.OrdinalIgnoreCase));

    private static bool IsUnsafeRelationship(string? type) => type is not null &&
        UnsafeRelationships.Any(suffix => type.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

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

}
