using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Materials;
using Moq;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PdfOcrTests
{
    private static byte[] Pdf(bool mixed = false)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(595, 842).AddText("Searchable text", 12, new PdfPoint(30, 750), font);
        var page = builder.AddPage(595, 842);
        if (mixed)
        {
            page.AddText("Heading", 12, new PdfPoint(30, 750), font);
            page.AddPng(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="), new PdfRectangle(30, 50, 100, 100));
        }
        return builder.Build();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ocr_reads_scan_and_mixed_pages_once_in_page_order(bool mixed)
    {
        var ocr = new Mock<IPdfPageOcr>(MockBehavior.Strict);
        ocr.Setup(x => x.ReadPageAsync(It.IsAny<byte[]>(), 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync("Tiếng Việt và English trong ảnh");
        var result = await DocumentUpload.ReadAsync("slides.pdf", new MemoryStream(Pdf(mixed)), default, ocr.Object);
        Assert.True(result.UsedOcr);
        Assert.Contains("Searchable text", result.Pages[0]);
        Assert.Equal("Tiếng Việt và English trong ảnh", result.Pages[1]);
        Assert.NotNull(result.TextHash);
        ocr.Verify(x => x.ReadPageAsync(It.IsAny<byte[]>(), 2, It.IsAny<CancellationToken>()), Times.Once);
        ocr.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Ocr_failure_is_explicit_and_cancellation_is_preserved()
    {
        var ocr = new Mock<IPdfPageOcr>();
        ocr.Setup(x => x.ReadPageAsync(It.IsAny<byte[]>(), 2, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidRequestException("OCR unavailable"));
        var error = await Assert.ThrowsAsync<InvalidRequestException>(() =>
            DocumentUpload.ReadAsync("scan.pdf", new MemoryStream(Pdf()), default, ocr.Object));
        Assert.Equal("OCR unavailable", error.Message);
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            DocumentUpload.ReadAsync("scan.pdf", new MemoryStream(Pdf()), cancel.Token, ocr.Object));
    }

    [Fact]
    public async Task Empty_ocr_does_not_invent_narration()
    {
        var ocr = new Mock<IPdfPageOcr>();
        ocr.Setup(x => x.ReadPageAsync(It.IsAny<byte[]>(), 2, It.IsAny<CancellationToken>())).ReturnsAsync("");
        var result = await DocumentUpload.ReadAsync("scan.pdf", new MemoryStream(Pdf()), default, ocr.Object);
        Assert.Equal("", result.Pages[1]);
    }
}
