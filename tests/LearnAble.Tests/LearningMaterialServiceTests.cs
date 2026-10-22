using System.IO.Compression;
using System.Text;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Materials;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class FakeMaterialStorage : IMaterialObjectStorage
{
    public FakeAudioStorage Inner { get; } = new();
    public string? MimeType { get; private set; }
    public Func<Task>? AfterUpload { get; set; }
    public async Task UploadAsync(string bucket, string key, Stream data, string contentType, CancellationToken ct)
    {
        MimeType = contentType;
        await Inner.UploadAsync(bucket, key, data, ct);
        if (AfterUpload is not null) await AfterUpload();
    }
    public Task DeleteAsync(string bucket, string key, CancellationToken ct) => Inner.DeleteAsync(bucket, key, ct);
    public Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct) => Inner.ExistsAsync(bucket, key, ct);
    public Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiry, CancellationToken ct) => Inner.GetReadUrlAsync(bucket, key, expiry, ct);
}

public class LearningMaterialServiceTests
{
    public static byte[] Docx(string text)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            void Add(string path, string value) { var entry = zip.CreateEntry(path); entry.LastWriteTime = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero); using var writer = new StreamWriter(entry.Open()); writer.Write(value); }
            Add("[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
            Add("_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
            Add("word/document.xml", $"<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t xml:space=\"preserve\">{System.Security.SecurityElement.Escape(text)}</w:t></w:r></w:p></w:body></w:document>");
        }
        return buffer.ToArray();
    }
    public static byte[] Pdf(string text)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(595, 842).AddText(text, 12, new PdfPoint(30, 750), font);
        return builder.Build();
    }
    private static async Task<LearnAbleDbContext> Database()
    {
        var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await db.Database.EnsureCreatedAsync(); return db;
    }
    public static LearningMaterialService Service(LearnAbleDbContext db, FakeMaterialStorage storage, IMaterialAccessContext? access = null) =>
        new(db, storage, Options.Create(new S3MaterialSettings()), NullLogger<LearningMaterialService>.Instance, access);
    private static async Task<CreateLearningMaterialRequest> Request(LearnAbleDbContext db) =>
        new((await db.Topics.FirstAsync()).TopicId, "A document", null, (await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer)).UserId, UserRole.Lecturer);
    private static Task<LearningMaterialDto> Create(LearningMaterialService service, CreateLearningMaterialRequest request, string text = "Hello material") =>
        service.CreateAsync(request, "file.docx", new MemoryStream(Docx(text)));
    private sealed record Access(bool CanManage) : IMaterialAccessContext;

    [Theory]
    [InlineData("pdf", "application/pdf")]
    [InlineData("docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("doc", "application/msword")]
    public async Task Upload_Stores_Actual_Type_And_Resets_Pipeline(string extension, string mime)
    {
        await using var db = await Database(); var storage = new FakeMaterialStorage(); var service = Service(db, storage);
        var bytes = extension switch { "pdf" => Pdf("Hello material"), "docx" => Docx("Hello material"), _ => await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures/simple.doc")) };
        var result = await service.CreateAsync(await Request(db), "file." + extension, new MemoryStream(bytes));
        var row = await db.LearningMaterials.SingleAsync(m => m.MaterialId == result.MaterialId);
        Assert.StartsWith($"material/{row.UniversityId}/{row.MaterialId}/", row.ObjectKey);
        Assert.Equal(bytes, storage.Inner.Objects[row.ObjectKey!]); Assert.Equal(mime, storage.MimeType);
        Assert.Equal("", row.FileUrl); Assert.Equal(64, row.FileSha256!.Length); Assert.Equal(64, row.TextSha256!.Length);
        Assert.True(result.HasManagedFile); Assert.Equal(MaterialStatus.Draft, result.Status);
        Assert.Equal(OcrStatus.Pending, row.OcrStatus); Assert.Null(row.OcrText); Assert.False(row.IsIndexed); Assert.False(row.IsTtsReady);
    }

    [Fact]
    public async Task Renamed_Or_Cross_Format_Duplicates_Are_Rejected_Before_S3()
    {
        await using var db = await Database(); var storage = new FakeMaterialStorage(); var service = Service(db, storage); var request = await Request(db);
        var first = await Create(service, request);
        var binary = await Assert.ThrowsAsync<MaterialConflictException>(() => service.CreateAsync(request, "renamed.docx", new MemoryStream(Docx("Hello material"))));
        Assert.Contains(first.MaterialId.ToString(), binary.Message);
        await Assert.ThrowsAsync<MaterialConflictException>(() => service.CreateAsync(request, "copy.pdf", new MemoryStream(Pdf("Hello material"))));
        await Assert.ThrowsAsync<MaterialConflictException>(() => Create(service, request, "Hello  \n  material"));
        await service.ArchiveAsync(first.MaterialId);
        await Assert.ThrowsAsync<MaterialConflictException>(() => Create(service, request)); Assert.Equal(1, storage.Inner.Uploads);
    }

    [Fact]
    public async Task Same_Document_In_Different_University_Is_Allowed()
    {
        await using var db = await Database(); var storage = new FakeMaterialStorage(); var service = Service(db, storage); var request = await Request(db);
        var first = await Create(service, request);
        var university = await db.Universities.FirstAsync(u => u.UniversityId != (db.LearningMaterials.Single(m => m.MaterialId == first.MaterialId)).UniversityId);
        var subject = new Subject { UniversityId = university.UniversityId, SubjectCode = "NEW" }; var topic = new Topic { SubjectId = subject.SubjectId };
        db.AddRange(subject, topic); await db.SaveChangesAsync();
        var second = await Create(service, request with { TopicId = topic.TopicId });
        Assert.NotEqual(first.MaterialId, second.MaterialId); Assert.Equal(2, storage.Inner.Uploads);
    }

    [Fact]
    public async Task Replace_Replay_Repair_And_Delete_Manage_Objects_Correctly()
    {
        await using var db = await Database(); var storage = new FakeMaterialStorage(); var service = Service(db, storage);
        var material = await Create(service, await Request(db));
        await service.PublishAsync(material.MaterialId);
        var before = await db.LearningMaterials.SingleAsync(m => m.MaterialId == material.MaterialId); var oldKey = before.ObjectKey!; var revision = before.Revision;
        var replay = await service.ReplaceFileAsync(material.MaterialId, "file.docx", new MemoryStream(Docx("Hello material")));
        Assert.False(replay.Created); Assert.Equal(revision, before.Revision); Assert.Equal(1, storage.Inner.Uploads);
        storage.Inner.Objects.Remove(oldKey);
        await service.ReplaceFileAsync(material.MaterialId, "file.docx", new MemoryStream(Docx("Hello material")));
        Assert.NotEqual(oldKey, before.ObjectKey); Assert.Equal(MaterialStatus.Draft, before.Status);
        before.OcrText = "old text"; before.IsIndexed = before.IsTtsReady = true;
        await service.ReplaceFileAsync(material.MaterialId, "new.pdf", new MemoryStream(Pdf("Different material")));
        Assert.Null(before.OcrText); Assert.False(before.IsIndexed); Assert.False(before.IsTtsReady);
        var link = await service.GetFileAsync(material.MaterialId); Assert.Contains("test-signature", link.Url);
        Assert.True(await service.DeleteAsync(material.MaterialId)); Assert.Empty(storage.Inner.Objects);
        Assert.False(await service.DeleteAsync(material.MaterialId));
    }

    [Fact]
    public async Task Storage_Failures_Preserve_Metadata_And_Can_Be_Retried()
    {
        await using var db = await Database(); var storage = new FakeMaterialStorage(); var service = Service(db, storage);
        var material = await Create(service, await Request(db)); var row = await db.LearningMaterials.SingleAsync(m => m.MaterialId == material.MaterialId); var key = row.ObjectKey;
        storage.Inner.FailUpload = true;
        await Assert.ThrowsAsync<AudioStorageException>(() => service.ReplaceFileAsync(material.MaterialId, "new.docx", new MemoryStream(Docx("New content"))));
        Assert.Equal(key, row.ObjectKey); storage.Inner.FailUpload = false; storage.Inner.FailDelete = true;
        await Assert.ThrowsAsync<AudioStorageException>(() => service.DeleteAsync(material.MaterialId));
        Assert.True(await db.LearningMaterials.AnyAsync(m => m.MaterialId == material.MaterialId));
        storage.Inner.FailDelete = false; Assert.True(await service.DeleteAsync(material.MaterialId));
    }

    [Fact]
    public async Task Concurrency_Failure_After_Upload_Cleans_New_File_And_Preserves_Winner()
    {
        await using var db = await Database(); var storage = new FakeMaterialStorage(); var service = Service(db, storage);
        var material = await Create(service, await Request(db)); var key = (await db.LearningMaterials.SingleAsync(m => m.MaterialId == material.MaterialId)).ObjectKey;
        storage.AfterUpload = async () =>
        {
            var row = await db.LearningMaterials.SingleAsync(m => m.MaterialId == material.MaterialId);
            db.Entry(row).Property(m => m.Revision).OriginalValue = Guid.NewGuid();
        };
        await Assert.ThrowsAsync<MaterialConflictException>(() => service.ReplaceFileAsync(material.MaterialId, "new.docx", new MemoryStream(Docx("New content"))));
        Assert.Single(storage.Inner.Objects); Assert.True(storage.Inner.Objects.ContainsKey(key!));
        Assert.Equal(key, (await db.LearningMaterials.SingleAsync(m => m.MaterialId == material.MaterialId)).ObjectKey);
    }

    private sealed class FailSaves : SaveChangesInterceptor
    {
        public bool Fail { get; set; }
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,
            InterceptionResult<int> result, CancellationToken ct = default) => Fail
                ? throw new DbUpdateException("Simulated database failure") : ValueTask.FromResult(result);
    }

    [Fact]
    public async Task Failed_Create_Rolls_Back_Upload_And_Failed_Delete_Can_Be_Retried()
    {
        var failure = new FailSaves();
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).AddInterceptors(failure).Options;
        await using var db = new LearnAbleDbContext(options); await db.Database.EnsureCreatedAsync();
        var storage = new FakeMaterialStorage(); var service = Service(db, storage); var request = await Request(db);
        failure.Fail = true;
        await Assert.ThrowsAsync<MaterialConflictException>(() => Create(service, request));
        Assert.Empty(storage.Inner.Objects); Assert.Equal(30, await db.LearningMaterials.CountAsync());
        failure.Fail = false;
        var material = await Create(service, request);
        failure.Fail = true;
        await Assert.ThrowsAsync<MaterialConflictException>(() => service.DeleteAsync(material.MaterialId));
        Assert.Empty(storage.Inner.Objects); Assert.True(await db.LearningMaterials.AnyAsync(m => m.MaterialId == material.MaterialId));
        failure.Fail = false;
        Assert.True(await service.DeleteAsync(material.MaterialId));
    }

    [Fact]
    public async Task Readers_Only_See_Published_And_Cannot_Manage()
    {
        await using var db = await Database(); var storage = new FakeMaterialStorage(); var manager = Service(db, storage); var reader = Service(db, storage, new Access(false));
        var material = await Create(manager, await Request(db));
        Assert.Null(await reader.GetByIdAsync(material.MaterialId));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => reader.GetFileAsync(material.MaterialId));
        Assert.All((await reader.GetAllAsync(new() { PageSize = 100 })).Items, m => Assert.Equal(MaterialStatus.Published, m.Status));
        await Assert.ThrowsAsync<InvalidRequestException>(() => reader.DeleteAsync(material.MaterialId));
        await manager.PublishAsync(material.MaterialId); Assert.NotNull(await reader.GetByIdAsync(material.MaterialId));
        await manager.ArchiveAsync(material.MaterialId); Assert.Null(await reader.GetByIdAsync(material.MaterialId));
    }

    [Fact]
    public async Task Legacy_Metadata_Can_Be_Renamed_And_Upgraded_But_Not_Used_As_A_Server_URL()
    {
        await using var db = await Database(); var storage = new FakeMaterialStorage(); var service = Service(db, storage);
        var legacy = await db.LearningMaterials.FirstAsync(m => m.MaterialType == MaterialType.PDF);
        Assert.False((await service.GetByIdAsync(legacy.MaterialId))!.HasManagedFile);
        await Assert.ThrowsAsync<MaterialConflictException>(() => service.GetFileAsync(legacy.MaterialId));
        var oldUrl = legacy.FileUrl;
        Assert.True(await service.UpdateAsync(legacy.MaterialId, new("Updated title", "Updated description"))); Assert.Equal(oldUrl, legacy.FileUrl);
        var result = await service.ReplaceFileAsync(legacy.MaterialId, "uploaded.docx", new MemoryStream(Docx("Upgrade legacy")));
        Assert.True(result.Created); Assert.True(result.Material.HasManagedFile); Assert.Equal("", legacy.FileUrl);
    }

    [Theory]
    [InlineData("x.exe")][InlineData("x.pdf")][InlineData("x.doc")][InlineData("x.docx")]
    public async Task Invalid_Content_Is_Rejected(string name)
    {
        await Assert.ThrowsAsync<InvalidRequestException>(() => DocumentUpload.ReadAsync(name, new MemoryStream("fake file"u8.ToArray()), default));
    }
    [Fact]
    public async Task Oversized_Documents_Are_Rejected() =>
        await Assert.ThrowsAsync<InvalidRequestException>(() => DocumentUpload.ReadAsync("big.pdf", new MemoryStream(new byte[DocumentUpload.MaxBytes + 1]), default));

    [Fact]
    public async Task Scan_Without_Text_Only_Has_Binary_Hash()
    {
        var builder = new PdfDocumentBuilder(); builder.AddPage(100, 100);
        var document = await DocumentUpload.ReadAsync("scan.pdf", new MemoryStream(builder.Build()), default);
        Assert.Null(document.TextHash); Assert.Equal(1, document.PageCount);
    }
}
