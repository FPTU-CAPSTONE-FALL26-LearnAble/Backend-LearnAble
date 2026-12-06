using System.IO.Compression;
using System.Xml.Linq;
using ClosedXML.Excel;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class AccountImportWorkbookHyperlinkTests
{
    [Theory]
    [InlineData("mailto:other@example.com")]
    [InlineData("https://example.com/profile")]
    [InlineData("http://example.com/profile")]
    public void HyperlinksImportCellTextInsteadOfTarget(string target)
    {
        var row = Assert.Single(AccountImportWorkbook.Parse("Staff", Workbook(target)));
        Assert.Equal("staff@example.com", row.Values["Email"]);
        Assert.Empty(row.Errors);
    }

    [Theory]
    [InlineData("file:///C:/accounts.xlsx")]
    [InlineData("ftp://example.com/accounts.xlsx")]
    public void UnsupportedHyperlinkSchemesRemainBlocked(string target)
    {
        var error = Assert.Throws<AccountImportException>(() => AccountImportWorkbook.Parse("Staff", Workbook(target)));
        Assert.Equal("EXTERNAL_LINKS_NOT_ALLOWED", error.Code);
    }

    [Fact]
    public void ExternalWorkbookRelationshipRemainsBlockedEvenWithHttpsTarget()
    {
        using var stream = new MemoryStream();
        stream.Write(Workbook("https://example.com/accounts.xlsx"));
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, true))
        {
            var entry = zip.Entries.Single(value => value.FullName.StartsWith("xl/worksheets/_rels/"));
            XDocument document;
            using (var input = entry.Open()) { document = XDocument.Load(input); }
            foreach (var relationship in document.Root!.Elements())
            {
                relationship.SetAttributeValue("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/externalLink");
            }
            var name = entry.FullName;
            entry.Delete();
            using var output = zip.CreateEntry(name).Open();
            document.Save(output);
        }
        var error = Assert.Throws<AccountImportException>(() => AccountImportWorkbook.Parse("Staff", stream.ToArray()));
        Assert.Equal("EXTERNAL_LINKS_NOT_ALLOWED", error.Code);
    }

    [Fact]
    public void HyperlinkFormulaRemainsBlocked()
    {
        var error = Assert.Throws<AccountImportException>(() => AccountImportWorkbook.Parse("Staff", Workbook("https://example.com", true)));
        Assert.Equal("FORMULAS_NOT_ALLOWED", error.Code);
    }

    private static byte[] Workbook(string target, bool formula = false)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Staffs");
        var headers = new[] { "UserCode", "FullName", "Email", "DateOfBirth", "Gender", "Phone" };
        for (var index = 0; index < headers.Length; index++) { sheet.Cell(1, index + 1).Value = headers[index]; }
        sheet.Cell(2, 1).Value = "STAFF001";
        sheet.Cell(2, 2).Value = "Import Staff";
        sheet.Cell(2, 3).Value = "staff@example.com";
        sheet.Cell(2, 3).SetHyperlink(new XLHyperlink(target));
        if (formula) { sheet.Cell(2, 3).FormulaA1 = "HYPERLINK(\"https://example.com\",\"staff@example.com\")"; }
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
