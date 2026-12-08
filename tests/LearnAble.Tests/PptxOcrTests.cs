using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Materials;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PptxOcrTests
{
    internal static byte[] Presentation(string text = "Heading", bool external = false, int images = 1)
    {
        using var output = new MemoryStream();
        output.Write(PptxUploadTests.Slides(text, "Second slide"));
        using (var zip = new ZipArchive(output, ZipArchiveMode.Update, true))
        {
            var entry = zip.GetEntry("ppt/slides/slide1.xml")!;
            XDocument slide;
            using (var stream = entry.Open()) { slide = XDocument.Load(stream); }
            XNamespace a = "http://schemas.openxmlformats.org/drawingml/2006/main";
            XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            for (var i = 0; i < images; i++)
            { slide.Root!.Add(new XElement(a + "blip", new XAttribute(r + (external ? "link" : "embed"), "image1"))); }
            entry.Delete();
            using (var writer = new StreamWriter(zip.CreateEntry("ppt/slides/slide1.xml").Open(), Encoding.UTF8))
            { writer.Write(slide.ToString()); }
            using (var writer = new StreamWriter(zip.CreateEntry("ppt/slides/_rels/slide1.xml.rels").Open(), Encoding.UTF8))
            {
                writer.Write("""
                    <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="image1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="../media/image1.png"/></Relationships>
                    """);
            }
            using var image = zip.CreateEntry("ppt/media/image1.png").Open();
            image.Write(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
        }
        return output.ToArray();
    }

    [Theory]
    [InlineData("")]
    [InlineData("Native heading")]
    public async Task Embedded_images_are_recognized_in_slide_order_and_repeated_images_use_cache(string text)
    {
        var ocr = new Mock<IImageOcr>(MockBehavior.Strict);
        ocr.Setup(x => x.ReadImageAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>())).ReturnsAsync("Nội dung ảnh English");
        var upload = await DocumentUpload.ReadAsync("slides.pptx", new MemoryStream(Presentation(text, images: 2)), default, imageOcr: ocr.Object);
        Assert.True(upload.UsedOcr);
        Assert.Equal(2, upload.PageCount);
        Assert.StartsWith(text, upload.Pages[0].Trim());
        Assert.Contains("Nội dung ảnh English", upload.Pages[0]);
        Assert.Equal("Second slide", upload.Pages[1].Trim());
        ocr.Verify(x => x.ReadImageAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Linked_images_and_excessive_image_counts_are_rejected_without_network_access()
    {
        var ocr = new Mock<IImageOcr>();
        ocr.Setup(x => x.ReadImageAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>())).ReturnsAsync("");
        var error = await Assert.ThrowsAsync<InvalidRequestException>(() => DocumentUpload.ReadAsync("linked.pptx",
            new MemoryStream(Presentation(external: true)), default, imageOcr: ocr.Object));
        Assert.Contains("linked images", error.Message);
        ocr.Verify(x => x.ReadImageAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
        await Assert.ThrowsAsync<InvalidRequestException>(() => DocumentUpload.ReadAsync("many.pptx",
            new MemoryStream(Presentation(images: 201)), default, imageOcr: ocr.Object));
    }

    [Fact]
    public async Task Failure_and_cancellation_are_explicit_and_empty_recognition_does_not_invent_text()
    {
        var ocr = new Mock<IImageOcr>();
        ocr.Setup(x => x.ReadImageAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidRequestException("OCR unavailable"));
        var error = await Assert.ThrowsAsync<InvalidRequestException>(() => DocumentUpload.ReadAsync("slides.pptx",
            new MemoryStream(Presentation()), default, imageOcr: ocr.Object));
        Assert.Equal("OCR unavailable", error.Message);
        ocr.Setup(x => x.ReadImageAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>())).ReturnsAsync("");
        var upload = await DocumentUpload.ReadAsync("slides.pptx", new MemoryStream(Presentation("")), default, imageOcr: ocr.Object);
        Assert.True(string.IsNullOrWhiteSpace(upload.Pages[0]));
        using var cancelled = new CancellationTokenSource();
        ocr.Setup(x => x.ReadImageAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>())).Returns<byte[], CancellationToken>((_, ct) =>
        { cancelled.Cancel(); return Task.FromCanceled<string>(ct); });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => DocumentUpload.ReadAsync("slides.pptx",
            new MemoryStream(Presentation()), cancelled.Token, imageOcr: ocr.Object));
    }
}
