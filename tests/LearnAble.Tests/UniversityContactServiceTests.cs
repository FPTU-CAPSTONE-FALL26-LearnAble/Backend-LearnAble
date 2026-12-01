using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using Moq;
using Xunit;
namespace LearnAble.BE.Tests;
public sealed class UniversityContactServiceTests
{
    [Fact]
    public async Task ServiceRejectsNonAdminEvenIfCalledOutsideController()
    {
        var repository = new Mock<IUniversityContactRepository>();
        var access = new Mock<IUniversityAccessContext>(); access.SetupGet(x => x.Role).Returns("Staff");
        var service = new UniversityContactService(repository.Object, access.Object, TimeProvider.System);
        var error = await Assert.ThrowsAsync<UniversityContactException>(() => service.GetAsync(Guid.NewGuid(), default));
        Assert.Equal(UniversityContactError.Forbidden, error.Error); repository.VerifyNoOtherCalls();
    }
    [Fact]
    public async Task DatabaseConcurrencyIsTranslatedToPreconditionFailed()
    {
        var repository = new Mock<IUniversityContactRepository>();
        var access = new Mock<IUniversityAccessContext>();
        access.SetupGet(x => x.Role).Returns("Admin"); access.SetupGet(x => x.IsSystemAdministrator).Returns(true);
        access.SetupGet(x => x.UserId).Returns(Guid.NewGuid());
        var row = new UniversityContactRequest(); var originalRevision = row.Revision;
        repository.Setup(x => x.FindAsync(row.RequestId, default)).ReturnsAsync(row);
        repository.Setup(x => x.SaveAsync(default)).ThrowsAsync(new RepositoryException(PersistenceFailure.Concurrency));
        var service = new UniversityContactService(repository.Object, access.Object, TimeProvider.System);
        var error = await Assert.ThrowsAsync<UniversityContactException>(() => service.UpdateAsync(row.RequestId, originalRevision, new(UniversityContactStatus.Closed, null), default));
        Assert.Equal(UniversityContactError.PreconditionFailed, error.Error);
    }
}
