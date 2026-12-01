using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Coding;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class CodingReviewTests
{
    private readonly Guid _attempt = Guid.NewGuid();
    private readonly Guid _question = Guid.NewGuid();
    private readonly Guid _university = Guid.NewGuid();
    private readonly Mock<IExamResultService> _results = new();
    private readonly Mock<ICodingReviewRepository> _repository = new();
    private readonly Mock<IUniversityAccessContext> _access = new();

    private CodingReviewService Service(ExamAttemptStatus status = ExamAttemptStatus.Submitted, string role = "Examiner")
    {
        _access.SetupGet(x => x.Role).Returns(role);
        _access.SetupGet(x => x.UserId).Returns(Guid.NewGuid());
        _access.SetupGet(x => x.UniversityId).Returns(_university);
        var questions = new List<ExamQuestionGradeDto> { new(_question, 1, QuestionType.Coding, "Frozen prompt", null, null,
            null, 10, 7, ExamGradingMethod.Automatic, null, null, null, [], []) };
        var detail = new ExamGradingDetailDto(_attempt, Guid.NewGuid(), Guid.NewGuid(), "Student", status,
            ExamGradingStatus.Pending, null, null, null, 10, Guid.NewGuid(), questions, null, null, null, false, null, null);
        _results.Setup(x => x.GetDetailAsync(_attempt, It.IsAny<Guid>(), false, It.IsAny<CancellationToken>())).ReturnsAsync(detail);
        return new(_results.Object, _repository.Object, _access.Object);
    }

    [Theory]
    [InlineData("Lecturer")]
    [InlineData("Student")]
    public async Task OnlyExaminerCanReadCode(string role)
    {
        var error = await Assert.ThrowsAsync<ExamResultException>(() => Service(role: role).ReviewAsync(_attempt, default));
        Assert.Equal(ExamResultError.Forbidden, error.Error);
        _repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ActiveAttemptCannotBeReviewed()
    {
        var error = await Assert.ThrowsAsync<ExamResultException>(() => Service(ExamAttemptStatus.Active).ReviewAsync(_attempt, default));
        Assert.Equal("ATTEMPT_NOT_SUBMITTED", error.Code);
        _repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task WrongQuestionIsRejectedBeforeLoadingSource()
    {
        await Assert.ThrowsAsync<ExamResultException>(() => Service().SubmissionAsync(_attempt, Guid.NewGuid(), Guid.NewGuid(), default));
        _repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task DetailReturnsSubmissionSourceAndKeepsPendingScoreNull()
    {
        var service = Service();
        var job = new CodingSubmission { SubmissionId = Guid.NewGuid(), SourceCode = "original submission", LanguageCode = "python3", Sequence = 2 };
        _repository.Setup(x => x.SubmissionAsync(_university, _attempt, _question, job.SubmissionId, default)).ReturnsAsync(job);
        _repository.Setup(x => x.LatestAsync(_university, _attempt, _question, default)).ReturnsAsync(
            new CodingReviewSubmission(job.SubmissionId, 2, false, "python3", "Pending", null, null, default, 1));
        var dto = await service.SubmissionAsync(_attempt, _question, job.SubmissionId, default);
        Assert.Equal("original submission", dto.SourceCode);
        Assert.True(dto.UsedForGrading);
        Assert.Null(dto.Submission.Score);
    }

    [Fact]
    public async Task RepositoryScopesSubmissionAndSelectsLatestNonRunWithoutSourceInHistory()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new LearnAbleDbContext(options);
        var old = new CodingSubmission { UniversityId = _university, ExamAttemptId = _attempt, QuestionId = _question, Sequence = 1, SourceCode = "old", Score = 1 };
        var latest = new CodingSubmission { UniversityId = _university, ExamAttemptId = _attempt, QuestionId = _question, Sequence = 2, SourceCode = "latest" };
        var run = new CodingSubmission { UniversityId = _university, ExamAttemptId = _attempt, QuestionId = _question, Sequence = 99, IsRun = true };
        db.AddRange(old, latest, run);
        await db.SaveChangesAsync();
        var repo = new CodingReviewRepository(db);
        Assert.Equal(latest.SubmissionId, (await repo.LatestAsync(_university, _attempt, _question, default))!.SubmissionId);
        Assert.Null(await repo.SubmissionAsync(Guid.NewGuid(), _attempt, _question, latest.SubmissionId, default));
        Assert.Null(await repo.SubmissionAsync(_university, Guid.NewGuid(), _question, latest.SubmissionId, default));
        Assert.Null(await repo.SubmissionAsync(_university, _attempt, Guid.NewGuid(), latest.SubmissionId, default));
        var page = await repo.HistoryAsync(_university, _attempt, _question, 1, 2, default);
        Assert.Equal(3, page.TotalCount);
        Assert.Equal(2, page.Items.Count);
    }
    [Fact]
    public async Task TenantOrAccountRejectionDoesNotLoadSubmissions()
    {
        var service = Service();
        _results.Setup(x => x.GetDetailAsync(_attempt, It.IsAny<Guid>(), false, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ExamResultException(ExamResultError.NotFound, "RESOURCE_NOT_FOUND", "Not found."));
        await Assert.ThrowsAsync<ExamResultException>(() => service.ReviewAsync(_attempt, default));
        _repository.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 101)]
    public async Task InvalidPaginationIsRejected(int page, int size)
    {
        var error = await Assert.ThrowsAsync<ExamResultException>(() => Service().HistoryAsync(_attempt, _question, page, size, default));
        Assert.Equal(ExamResultError.InvalidRequest, error.Error);
    }

    [Fact]
    public async Task UnknownSubmissionReturnsNotFound()
    {
        var service = Service();
        var error = await Assert.ThrowsAsync<ExamResultException>(() => service.SubmissionAsync(_attempt, _question, Guid.NewGuid(), default));
        Assert.Equal(ExamResultError.NotFound, error.Error);
    }

    [Fact]
    public void ControllerRequiresExaminerAndDisablesCaching()
    {
        var type = typeof(LearnAble.BE.API.Controllers.ExaminerCodingReviewController);
        var auth = Assert.Single(type.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
            .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>());
        Assert.Equal("Examiner", auth.Roles);
        var cache = Assert.Single(type.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.ResponseCacheAttribute), true)
            .Cast<Microsoft.AspNetCore.Mvc.ResponseCacheAttribute>());
        Assert.True(cache.NoStore);
    }
}
