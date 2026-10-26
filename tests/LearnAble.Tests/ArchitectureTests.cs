using LearnAble.BE.API.Controllers;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void ApiAssemblyDoesNotReferencePersistenceOrInfrastructureAssemblies()
    {
        var references = typeof(ExamSubjectsController).Assembly.GetReferencedAssemblies().Select(x => x.Name!).ToList();
        Assert.Contains("LearnAble.BE.Services", references);
        Assert.DoesNotContain(references, name => name.StartsWith("LearnAble.BE.Repositories", StringComparison.Ordinal) ||
            name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) || name.StartsWith("Npgsql", StringComparison.Ordinal) ||
            name.StartsWith("AWSSDK", StringComparison.Ordinal));
    }

    [Fact]
    public void LowerLayersNeverReferenceHigherLayers()
    {
        var serviceReferences = typeof(IExamAuthoringService).Assembly.GetReferencedAssemblies().Select(x => x.Name).ToList();
        Assert.Contains("LearnAble.BE.Repositories", serviceReferences);
        Assert.DoesNotContain("LearnAble.BE.API", serviceReferences);
        var dataReferences = typeof(LearnAbleDbContext).Assembly.GetReferencedAssemblies().Select(x => x.Name).ToList();
        Assert.DoesNotContain("LearnAble.BE.API", dataReferences);
        Assert.DoesNotContain("LearnAble.BE.Services", dataReferences);
    }

    [Fact]
    public async Task ApplicationBoundaryTranslatesInfrastructureErrors()
    {
        var exception = await Assert.ThrowsAsync<ServicePersistenceException>(() => ServiceExceptionBoundary.ExecuteAsync(
            () => Task.FromException(new RepositoryException(LearnAble.BE.Repositories.Exceptions.PersistenceFailure.ForeignKey))));
        Assert.Equal(ServicePersistenceFailure.ForeignKey, exception.Failure);
        await Assert.ThrowsAsync<ServiceStorageException>(() => ServiceExceptionBoundary.ExecuteAsync(() => Task.FromException(new FileStorageException())));
        await Assert.ThrowsAsync<OperationCanceledException>(() => ServiceExceptionBoundary.ExecuteAsync(() => Task.FromException(new OperationCanceledException())));
    }
    [Fact]
    public void ApiProjectOnlyReferencesTheServiceProject()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "LearnAble.BE.sln"))) root = root.Parent;
        Assert.NotNull(root);
        var project = System.Xml.Linq.XDocument.Load(Path.Combine(root!.FullName, "src", "LearnAble.API", "LearnAble.API.csproj"));
        var references = project.Descendants("ProjectReference").Select(x => x.Attribute("Include")!.Value).ToList();
        Assert.Single(references);
        Assert.EndsWith("LearnAble.Services.csproj", references[0], StringComparison.Ordinal);
        Assert.DoesNotContain(project.Descendants("PackageReference"), x => x.Attribute("Include")!.Value.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
    }

    [Fact]
    public void PublicAndPersistenceEnumsKeepTheSameNamesAndNumericValues()
    {
        var serviceAssembly = typeof(IExamAuthoringService).Assembly;
        var repositoryAssembly = typeof(LearnAbleDbContext).Assembly;
        foreach (var type in serviceAssembly.GetTypes().Where(x => x.IsEnum && x.Namespace == "LearnAble.BE.Services.Enums"))
        {
            var persisted = repositoryAssembly.GetType("LearnAble.BE.Repositories.Enums." + type.Name);
            Assert.NotNull(persisted);
            Assert.Equal(Enum.GetNames(persisted!), Enum.GetNames(type));
            foreach (var name in Enum.GetNames(type))
                Assert.Equal(Convert.ToInt64(Enum.Parse(persisted!, name)), Convert.ToInt64(Enum.Parse(type, name)));
        }
    }

}
