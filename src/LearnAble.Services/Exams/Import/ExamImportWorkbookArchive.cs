using System.IO.Compression;
using System.Xml;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Exams.Import;

internal static class ExamImportWorkbookArchive
{
    private const long MaximumExpandedBytes = 64 * 1024 * 1024;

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
            if (!names.Add(name) || name.Contains("..", StringComparison.Ordinal) ||
                (!name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".rels", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".psmdcp", StringComparison.OrdinalIgnoreCase)) ||
                name.StartsWith("xl/embeddings/", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("xl/drawings/", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("xl/connections.xml", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidRequestException("Macros, embedded objects and external connections are not supported.");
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
                    if (reader.GetAttribute("ContentType")?.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        throw new InvalidRequestException("Macro-enabled workbooks are not supported.");
                    }
                }
                if (reader.NodeType == XmlNodeType.Element &&
                    ((reader.LocalName == "f" && name.StartsWith("xl/worksheets/", StringComparison.OrdinalIgnoreCase)) ||
                     reader.GetAttribute("TargetMode") == "External"))
                {
                    throw new InvalidRequestException("Formulas and external links are not supported.");
                }
            }
        }
    }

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
