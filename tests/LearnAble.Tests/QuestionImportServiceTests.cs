using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Questions.Import;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class QuestionImportServiceTests
{
    [Fact]
    public async Task Foreign_Subject_Is_Rejected_Before_Parsing_File()
    {
        var repository = new Mock<IQuestionImportRepository>();
        var codec = new Mock<IQuestionImportWorkbook>();
        var service = new QuestionImportService(repository.Object, codec.Object);
        using var file = new MemoryStream([1]);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.ValidateAsync(Guid.NewGuid(), "questions.xlsx", file, CancellationToken.None));
        codec.Verify(c => c.ReadAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Save_Failure_Does_Not_Commit_And_Disposes_Transaction()
    {
        var template = QuestionImportWorkbookTests.Catalog();
        var catalog = new QuestionImportCatalog(template.SubjectId, template.SubjectCode, template.SubjectName, true,
            new[] { new QuestionImportTopic(template.Topics[0].Id, null, "SQL Basics", true) },
            new[] { new QuestionImportExamType(template.ExamTypes[0].Id, "MID", "Midterm", true) });
        var repository = new Mock<IQuestionImportRepository>();
        var transaction = new Mock<IRepositoryTransaction>();
        repository.Setup(r => r.GetCatalogAsync(template.SubjectId, It.IsAny<CancellationToken>())).ReturnsAsync(catalog);
        repository.Setup(r => r.IsLecturerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        repository.Setup(r => r.FindDuplicatesAsync(It.IsAny<IReadOnlyList<QuestionImportCandidate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<QuestionImportCandidate>());
        repository.Setup(r => r.BeginImportAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid[]>(), It.IsAny<Guid[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(transaction.Object);
        repository.Setup(r => r.SaveBatchAsync(It.IsAny<IReadOnlyList<Question>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RepositoryException(PersistenceFailure.ForeignKey));
        var service = new QuestionImportService(repository.Object, new QuestionImportWorkbook());
        var download = await service.GetTemplateAsync(template.SubjectId, CancellationToken.None);
        var bytes = QuestionImportWorkbookTests.FillExamples(download.Content);
        using var validate = new MemoryStream(bytes);
        var preview = await service.ValidateAsync(template.SubjectId, download.FileName, validate, CancellationToken.None);
        Assert.True(preview.CanImport);
        Assert.Empty(preview.Warnings);
        using var upload = new MemoryStream(bytes);
        var error = await Assert.ThrowsAsync<ServicePersistenceException>(() => service.ImportAsync(new QuestionImportRequest(template.SubjectId, Guid.NewGuid(), preview.FileSha256, false, null),
            download.FileName, upload, CancellationToken.None));
        Assert.Equal(ServicePersistenceFailure.ForeignKey, error.Failure);
        transaction.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
        transaction.Verify(t => t.DisposeAsync(), Times.Once);
    }
}
