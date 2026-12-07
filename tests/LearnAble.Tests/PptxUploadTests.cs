using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Materials;
using LearnAble.BE.Services.Mappings;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PptxUploadTests
{
    internal static byte[] Slides(params string[] texts)
    {
        using var output = new MemoryStream();
        output.Write(Presentation(texts[0]));
        using (var zip = new ZipArchive(output, ZipArchiveMode.Update, true))
        {
            void Part(string name, string xml)
            {
                zip.GetEntry(name)?.Delete();
                using var writer = new StreamWriter(zip.CreateEntry(name).Open(), Encoding.UTF8);
                writer.Write(xml);
            }
            XNamespace p = "http://schemas.openxmlformats.org/presentationml/2006/main";
            XNamespace a = "http://schemas.openxmlformats.org/drawingml/2006/main";
            XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            XNamespace rel = "http://schemas.openxmlformats.org/package/2006/relationships";
            Part("ppt/presentation.xml", new XElement(p + "presentation", new XElement(p + "sldIdLst",
                texts.Select((_, i) => new XElement(p + "sldId", new XAttribute("id", 256 + i), new XAttribute(r + "id", $"s{i}"))))).ToString());
            Part("ppt/_rels/presentation.xml.rels", new XElement(rel + "Relationships", texts.Select((_, i) =>
                new XElement(rel + "Relationship", new XAttribute("Id", $"s{i}"), new XAttribute("Type", r.NamespaceName + "/slide"),
                    new XAttribute("Target", $"slides/slide{i + 1}.xml")))).ToString());
            // ZIP entry order must not determine presentation order.
            foreach (var i in Enumerable.Range(0, texts.Length).Reverse())
            {
                Part($"ppt/slides/slide{i + 1}.xml", new XElement(p + "sld",
                    new XElement(a + "p", new XElement(a + "r", new XElement(a + "t", texts[i])))).ToString());
            }
        }
        return output.ToArray();
    }

    internal static byte[] Presentation(string text, bool external = false, bool macro = false)
    {
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
        {
            void Part(string name, string xml)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open(), Encoding.UTF8);
                writer.Write(xml);
            }
            Part("[Content_Types].xml", """
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Override PartName="/ppt/presentation.xml" ContentType="application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml"/></Types>
                """);
            Part("_rels/.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="r1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="ppt/presentation.xml"/></Relationships>
                """);
            Part("ppt/presentation.xml", """
                <p:presentation xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><p:sldIdLst><p:sldId id="256" r:id="slide1"/></p:sldIdLst></p:presentation>
                """);
            Part("ppt/_rels/presentation.xml.rels", $"""
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="slide1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/slide" Target="slides/slide1.xml" TargetMode="{(external ? "External" : "Internal")}"/></Relationships>
                """);
            XNamespace p = "http://schemas.openxmlformats.org/presentationml/2006/main";
            XNamespace a = "http://schemas.openxmlformats.org/drawingml/2006/main";
            Part("ppt/slides/slide1.xml", new XElement(p + "sld", new XElement(a + "p", new XElement(a + "r", new XElement(a + "t", text)))).ToString());
            if (macro) { Part("ppt/vbaProject.bin", "macro"); }
        }
        return output.ToArray();
    }

    [Fact]
    public async Task Valid_Presentation_Has_Type_Mime_And_Normalized_Text_Hash()
    {
        var upload = await DocumentUpload.ReadAsync("slides.PPTX", new MemoryStream(Presentation("Xin chào  lớp học")), default);
        var normalized = await DocumentUpload.ReadAsync("other.pptx", new MemoryStream(Presentation("Xin chào lớp học")), default);
        Assert.Equal(LearnAble.BE.Repositories.Enums.MaterialType.PPTX, upload.Type);
        Assert.Equal("application/vnd.openxmlformats-officedocument.presentationml.presentation", upload.MimeType);
        Assert.NotNull(upload.TextHash);
        Assert.Equal(normalized.TextHash, upload.TextHash);
        Assert.Equal(upload.Type, upload.Type.ToContract().ToPersistence());
        Assert.Equal(1, upload.PageCount);
        Assert.Equal("Xin chào  lớp học", Assert.Single(upload.Pages).Trim());
    }

    [Fact]
    public async Task Slides_Keep_Presentation_Order_And_Empty_Slides_Without_Ocr()
    {
        var ocr = new Moq.Mock<IPdfPageOcr>(Moq.MockBehavior.Strict);
        var upload = await DocumentUpload.ReadAsync("slides.pptx", new MemoryStream(Slides("First", "", "Third")), default, ocr.Object);
        Assert.Equal(3, upload.PageCount);
        Assert.Equal(new[] { "First", "", "Third" }, upload.Pages.Select(p => p.Trim()));
        Assert.False(upload.UsedOcr);
        ocr.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Excessive_Per_Slide_Narration_Is_Rejected() =>
        await Assert.ThrowsAsync<InvalidRequestException>(() => DocumentUpload.ReadAsync("slides.pptx",
            new MemoryStream(Presentation(new string('x', 100001))), default));

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task External_Slides_And_Macros_Are_Rejected(bool external, bool macro) =>
        await Assert.ThrowsAsync<InvalidRequestException>(() => DocumentUpload.ReadAsync("slides.pptx",
            new MemoryStream(Presentation("Text", external, macro)), default));

    [Fact]
    public async Task Renamed_Word_File_Is_Rejected() =>
        await Assert.ThrowsAsync<InvalidRequestException>(() => DocumentUpload.ReadAsync("slides.pptx",
            new MemoryStream(LearningMaterialServiceTests.Docx("Not a presentation")), default));
}
