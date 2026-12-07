using System.IO.Compression;
using System.Xml.Linq;
using ClosedXML.Excel;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class AccountImportWorkbookPhotoTests
{
    private static byte[] Workbook(string role, Action<IXLWorksheet>? configure = null)
    {
        var template = AccountImportWorkbook.Template(role, new AccountImportReferences(new(), new(), new()));
        using var book = new XLWorkbook(new MemoryStream(template.Content));
        var sheet = book.Worksheet(AccountImportWorkbook.Sheet(role));
        for (var row = 2; row <= 3; row++)
        {
            sheet.Cell(row, 1).Value = "USER" + row;
            sheet.Cell(row, 2).Value = "Import User " + row;
            sheet.Cell(row, 3).Value = $"user{row}@example.invalid";
        }
        configure?.Invoke(sheet);
        using var output = new MemoryStream(); book.SaveAs(output); return output.ToArray();
    }
    private static void Picture(IXLWorksheet sheet, int row, int? column = null)
    {
        using var image = new MemoryStream(UserPhotoTests.Png());
        sheet.AddPicture(image).MoveTo(sheet.Cell(row, column ?? sheet.Row(1).LastCellUsed()!.Address.ColumnNumber));
    }
    private static byte[] Edit(byte[] bytes, string name, Action<XDocument> edit)
    {
        using var output = new MemoryStream(); output.Write(bytes);
        using (var zip = new ZipArchive(output, ZipArchiveMode.Update, true))
        {
            var entry = zip.GetEntry(name)!; XDocument xml;
            using (var input = entry.Open()) { xml = XDocument.Load(input); }
            edit(xml); entry.Delete();
            using var changed = zip.CreateEntry(name).Open(); xml.Save(changed);
        }
        return output.ToArray();
    }

    [Theory]
    [InlineData("Student")]
    [InlineData("Lecturer")]
    [InlineData("Examiner")]
    [InlineData("Staff")]
    public async Task AllTemplatesSupportPhotosMappedByAnchorNotInsertionOrder(string role)
    {
        var bytes = Workbook(role, sheet => { Picture(sheet, 3); Picture(sheet, 2); });
        var rows = AccountImportWorkbook.Parse(role, bytes);
        var photos = await AccountImportWorkbookPhotos.ReadAsync(bytes, role, rows, false, default);
        Assert.Equal(new[] { 2, 3 }, photos.Keys.Order().ToArray());
        Assert.All(rows, row => Assert.Empty(row.Errors));
        Assert.All(photos.Values, photo => Assert.Equal("image/png", photo.ContentType));
        using var zip = new MemoryStream(UserPhotoTests.Zip(("USER2.png", UserPhotoTests.Png())));
        Assert.Single(await AccountImportPhotoArchive.ReadAsync(zip, role, rows, default));
    }

    [Theory]
    [InlineData("Student")]
    [InlineData("Lecturer")]
    [InlineData("Examiner")]
    [InlineData("Staff")]
    public async Task OldTemplatesWithoutPhotoColumnStillParse(string role)
    {
        var bytes = Workbook(role, sheet => sheet.Column(sheet.Row(1).LastCellUsed()!.Address.ColumnNumber).Delete());
        var rows = AccountImportWorkbook.Parse(role, bytes);
        Assert.Equal(2, rows.Count);
        Assert.Empty(await AccountImportWorkbookPhotos.ReadAsync(bytes, role, rows, false, default));
    }

    [Fact]
    public async Task DuplicateImagesInvalidateRowAndRemoveItsPreviouslyParsedPhoto()
    {
        var bytes = Workbook("Staff", sheet => { Picture(sheet, 2); Picture(sheet, 2); });
        var rows = AccountImportWorkbook.Parse("Staff", bytes);
        Assert.Empty(await AccountImportWorkbookPhotos.ReadAsync(bytes, "Staff", rows, false, default));
        Assert.Contains(rows[0].Errors, error => error.Code == "DUPLICATE_PHOTO");
    }

    [Fact]
    public async Task WrongColumnAndPhotoTextHaveRowErrors()
    {
        var bytes = Workbook("Staff", sheet => { Picture(sheet, 2, 2); sheet.Cell(3, 7).Value = "C:/photos/user3.png"; });
        var rows = AccountImportWorkbook.Parse("Staff", bytes);
        Assert.Empty(await AccountImportWorkbookPhotos.ReadAsync(bytes, "Staff", rows, false, default));
        Assert.Contains(rows[0].Errors, error => error.Code == "INVALID_PHOTO_ANCHOR");
        Assert.Contains(rows[1].Errors, error => error.Code == "PHOTO_MUST_BE_EMBEDDED");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task HeaderAndUnmatchedRowsCannotReceivePictures(int row)
    {
        var bytes = Workbook("Staff", sheet => Picture(sheet, row));
        var rows = AccountImportWorkbook.Parse("Staff", bytes);
        var error = await Assert.ThrowsAsync<AccountImportException>(() => AccountImportWorkbookPhotos.ReadAsync(bytes, "Staff", rows, false, default));
        Assert.Equal("UNMATCHED_PHOTO", error.Code);
    }

    [Fact]
    public async Task MixedPhotoSourcesAreRejectedEvenIfImageIsInvalid()
    {
        var bytes = Workbook("Staff", sheet => Picture(sheet, 2, 2));
        var rows = AccountImportWorkbook.Parse("Staff", bytes);
        var error = await Assert.ThrowsAsync<AccountImportException>(() => AccountImportWorkbookPhotos.ReadAsync(bytes, "Staff", rows, true, default));
        Assert.Equal("PHOTO_SOURCE_CONFLICT", error.Code);
    }

    [Fact]
    public async Task AbsoluteAnchorCannotBeSilentlyAssignedToARow()
    {
        var bytes = Workbook("Staff", sheet => Picture(sheet, 2));
        var rows = AccountImportWorkbook.Parse("Staff", bytes);
        bytes = Edit(bytes, "xl/drawings/drawing1.xml", xml =>
        {
            var anchor = xml.Root!.Elements().First();
            anchor.Name = anchor.Name.Namespace + "absoluteAnchor";
            anchor.Elements().Where(e => e.Name.LocalName is "from" or "to").Remove();
        });
        var error = await Assert.ThrowsAsync<AccountImportException>(() => AccountImportWorkbookPhotos.ReadAsync(bytes, "Staff", rows, false, default));
        Assert.Equal("UNMATCHED_PHOTO", error.Code);
    }

    [Fact]
    public async Task CorruptedImageHasPhotoValidationError()
    {
        var bytes = Workbook("Staff", sheet => Picture(sheet, 2));
        var rows = AccountImportWorkbook.Parse("Staff", bytes);
        using var output = new MemoryStream(); output.Write(bytes);
        using (var zip = new ZipArchive(output, ZipArchiveMode.Update, true))
        {
            var entry = zip.Entries.Single(e => e.FullName.StartsWith("xl/media/")); var name = entry.FullName; entry.Delete();
            using var changed = zip.CreateEntry(name).Open(); changed.Write(new byte[] { 1, 2, 3 });
        }
        Assert.Empty(await AccountImportWorkbookPhotos.ReadAsync(output.ToArray(), "Staff", rows, false, default));
        Assert.Contains(rows[0].Errors, error => error.Field == "Photo");
    }

    [Fact]
    public void RichInCellImagesAndOversizedMediaAreRejectedBeforeWorkbookLoad()
    {
        byte[] AddPart(string name, int size)
        {
            using var output = new MemoryStream(); output.Write(Workbook("Staff"));
            using (var zip = new ZipArchive(output, ZipArchiveMode.Update, true))
            { using var part = zip.CreateEntry(name).Open(); part.Write(new byte[size]); }
            return output.ToArray();
        }
        Assert.Equal("UNSUPPORTED_PHOTO_STORAGE", Assert.Throws<AccountImportException>(() => AccountImportWorkbook.Parse("Staff", AddPart("xl/richData/image.bin", 1))).Code);
        Assert.Equal("PHOTO_TOO_LARGE", Assert.Throws<AccountImportException>(() => AccountImportWorkbook.Parse("Staff", AddPart("xl/media/oversized.png", 5 * 1024 * 1024 + 1))).Code);
    }
}
