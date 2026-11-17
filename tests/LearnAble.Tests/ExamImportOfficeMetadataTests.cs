using System.IO.Compression;
using System.Xml.Linq;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Exams.Import;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamImportOfficeMetadataTests
{
    private static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace ContentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";
    private static readonly Lazy<byte[]> Students = new(() => ExamStudentImportWorkbookTests.Fill(
        new ExamStudentImportWorkbook().CreateTemplate().Content, sheet => sheet.Cell(2, 1).Value = "00001234"));
    private static readonly Lazy<byte[]> Invigilators = new(() =>
    {
        using var input = new MemoryStream(new ExamInvigilatorImportWorkbook().CreateTemplate().Content);
        using var workbook = new ClosedXML.Excel.XLWorkbook(input);
        workbook.Worksheet("Invigilators").Cell(2, 1).Value = "LEC0001";
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    });

    internal static byte[] ChangeArchive(byte[] bytes, Action<ZipArchive> change)
    {
        using var output = new MemoryStream();
        output.Write(bytes);
        using (var archive = new ZipArchive(output, ZipArchiveMode.Update, true)) change(archive);
        return output.ToArray();
    }

    internal static void ChangeXml(ZipArchive archive, string name, Action<XDocument> change)
    {
        var entry = archive.GetEntry(name)!;
        XDocument document;
        using (var stream = entry.Open()) document = XDocument.Load(stream);
        change(document);
        entry.Delete();
        using var result = archive.CreateEntry(name).Open();
        document.Save(result);
    }

    internal static byte[] AddOfficeMetadata(byte[] bytes, bool macroCapableDeclaration = false) => ChangeArchive(bytes, archive =>
    {
        ChangeXml(archive, "xl/workbook.xml", document =>
        {
            var root = document.Root!;
            XNamespace x15 = "http://schemas.microsoft.com/office/spreadsheetml/2010/11/main";
            XNamespace xls5 = "http://schemas.microsoft.com/office/excel/2003/main";
            XNamespace dbsheet = "http://www.wps.cn/officeDocument/2017/etCustomData";
            XNamespace mc = "http://schemas.openxmlformats.org/markup-compatibility/2006";
            root.SetAttributeValue(XNamespace.Xmlns + "x15", x15.NamespaceName);
            root.SetAttributeValue(XNamespace.Xmlns + "xls5", xls5.NamespaceName);
            root.SetAttributeValue(XNamespace.Xmlns + "dbsheet", dbsheet.NamespaceName);
            root.SetAttributeValue(XNamespace.Xmlns + "mc", mc.NamespaceName);
            root.SetAttributeValue(mc + "Ignorable", "x15 xls5 dbsheet");
            root.Element(Spreadsheet + "workbookPr")!.SetAttributeValue("codeName", "ThisWorkbook");
            root.Add(new XElement(Spreadsheet + "extLst",
                new XElement(Spreadsheet + "ext", new XAttribute("uri", "{79F54976-1DA5-4618-B147-4CDE4B953A38}"),
                    new XElement(x15 + "workbookPr", new XAttribute("chartTrackingRefBase", "1"))),
                new XElement(Spreadsheet + "ext", new XAttribute("uri", "wps-metadata"),
                    new XElement(dbsheet + "metadata", new XAttribute("codeName", "Students")),
                    new XElement(xls5 + "metadata"))));
        });
        ChangeXml(archive, "xl/worksheets/sheet1.xml", document =>
        {
            var root = document.Root!;
            var properties = root.Element(Spreadsheet + "sheetPr");
            if (properties is null)
            {
                properties = new XElement(Spreadsheet + "sheetPr");
                root.AddFirst(properties);
            }
            properties.SetAttributeValue("codeName", "Sheet1");
        });
        if (macroCapableDeclaration)
        {
            // A capability marker alone is not a VBA project. Some editors retain it after removing macros.
            ChangeXml(archive, "[Content_Types].xml", document =>
                document.Root!.Elements().Single(e => (string?)e.Attribute("ContentType") == "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")
                    .SetAttributeValue("ContentType", "application/vnd.ms-excel.sheet.macroEnabled.main+xml"));
        }
    });

    private static async Task Read(bool student, byte[] bytes)
    {
        if (student)
        {
            var result = await new ExamStudentImportWorkbook().ReadAsync("students.xlsx", new MemoryStream(bytes), default);
            Assert.Empty(result.Errors);
            Assert.Equal("00001234", Assert.Single(result.Rows).StudentCode);
            Assert.All(result.Rows, row => Assert.Empty(row.Errors));
        }
        else
        {
            var result = await new ExamInvigilatorImportWorkbook().ReadAsync("invigilators.xlsx", new MemoryStream(bytes), default);
            Assert.Empty(result.Errors);
            Assert.Equal("LEC0001", Assert.Single(result.Rows).LecturerCode);
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task Excel_Wps_Metadata_Without_Executable_Content_Is_Accepted(bool student, bool macroCapableDeclaration)
    {
        await Read(student, AddOfficeMetadata(student ? Students.Value : Invigilators.Value, macroCapableDeclaration));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ordinary_Printer_Settings_Are_Not_Misidentified_As_Vba(bool student)
    {
        var bytes = ChangeArchive(AddOfficeMetadata(student ? Students.Value : Invigilators.Value), archive =>
        {
            using var part = archive.CreateEntry("xl/printerSettings/printerSettings1.bin").Open();
            part.Write(new byte[] { 1, 2, 3, 4 });
        });
        await Read(student, bytes);
    }

    public static IEnumerable<object[]> UnsafeParts()
    {
        foreach (var student in new[] { true, false })
        foreach (var name in new[] { "xl/vbaProject.bin", "XL/VBAPROJECT.BIN", "xl/vbaData.xml", "xl/activeX/activeX1.xml",
            "xl/activeX/activeX1.bin", "xl/ctrlProps/ctrlProp1.xml", "xl/embeddings/oleObject1.bin", "xl/embeddings/object.xlsx",
            "xl/externalLinks/externalLink1.xml", "xl/connections.xml", "xl/queryTables/queryTable1.xml", "xl/macrosheets/sheet1.xml" })
            yield return new object[] { student, name };
    }

    [Theory]
    [MemberData(nameof(UnsafeParts))]
    public async Task Real_Unsafe_Parts_Are_Rejected_Even_With_Office_Metadata(bool student, string name)
    {
        var bytes = ChangeArchive(AddOfficeMetadata(student ? Students.Value : Invigilators.Value), archive =>
        {
            using var writer = new StreamWriter(archive.CreateEntry(name).Open());
            writer.Write("<unsafe />");
        });
        var error = await Assert.ThrowsAsync<InvalidRequestException>(() => Read(student, bytes));
        Assert.Contains("Macros, embedded objects and external connections", error.Message);
    }

    [Theory]
    [InlineData("vbaProject")]
    [InlineData("activeXControlBinary")]
    [InlineData("oleObject")]
    [InlineData("package")]
    [InlineData("connections")]
    [InlineData("externalLink")]
    [InlineData("queryTable")]
    public async Task Unsafe_Relationship_Is_Rejected_Regardless_Of_Part_Name(string relationship)
    {
        var bytes = ChangeArchive(Students.Value, archive =>
        {
            ChangeXml(archive, "xl/_rels/workbook.xml.rels", document => document.Root!.Add(
                new XElement(document.Root.Name.Namespace + "Relationship", new XAttribute("Id", "rIdUnsafe"),
                    new XAttribute("Type", "http://schemas.microsoft.com/office/2006/relationships/" + relationship),
                    new XAttribute("Target", "metadata.xml"))));
        });
        var error = await Assert.ThrowsAsync<InvalidRequestException>(() => Read(true, bytes));
        Assert.Contains("Macros, embedded objects and external connections", error.Message);
    }

    [Theory]
    [InlineData("application/vnd.ms-office.vbaProject")]
    [InlineData("application/vnd.ms-office.activeX+xml")]
    [InlineData("application/vnd.openxmlformats-officedocument.oleObject")]
    [InlineData("application/vnd.openxmlformats-officedocument.spreadsheetml.connections+xml")]
    public async Task Unsafe_Content_Type_Is_Rejected_Regardless_Of_Part_Name(string contentType)
    {
        var bytes = ChangeArchive(Students.Value, archive => ChangeXml(archive, "[Content_Types].xml", document =>
            document.Root!.Add(new XElement(ContentTypes + "Override", new XAttribute("PartName", "/xl/metadata.xml"),
                new XAttribute("ContentType", contentType)))));
        var error = await Assert.ThrowsAsync<InvalidRequestException>(() => Read(true, bytes));
        Assert.Contains("Macros, embedded objects and external connections", error.Message);
    }
}
