using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Implementations;
using Xunit;

namespace LearnAble.BE.Tests;
public sealed class OfficialExamArchitectureTests
{
    [Theory]
    [InlineData(typeof(SealedExamPaperService))]
    [InlineData(typeof(ExamShiftLifecycleService))]
    public void ServicesDoNotInjectPersistenceImplementationsOrEfContexts(Type serviceType)
    {
        foreach (var parameter in serviceType.GetConstructors().SelectMany(constructor => constructor.GetParameters()))
        {
            CheckServiceDependency(parameter.ParameterType);
        }
    }

    [Theory]
    [InlineData(typeof(IExamPaperVersionRepository))]
    [InlineData(typeof(IExamShiftLifecycleRepository))]
    public void RepositoryMethodsDoNotExposeQueryable(Type repositoryType)
    {
        foreach (var method in repositoryType.GetMethods())
        {
            Assert.False(ContainsQueryable(method.ReturnType));
            Assert.All(method.GetParameters(), parameter => Assert.False(ContainsQueryable(parameter.ParameterType)));
        }
    }

    private static void CheckServiceDependency(Type dependencyType)
    {
        var typeNamespace = dependencyType.Namespace ?? string.Empty;
        Assert.False(typeNamespace.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
        if (typeNamespace.StartsWith("LearnAble.BE.Repositories", StringComparison.Ordinal))
        {
            Assert.True(dependencyType.IsInterface, "Service dependencies must use repository/infrastructure interfaces.");
        }

        foreach (var argument in dependencyType.GetGenericArguments())
        {
            CheckServiceDependency(argument);
        }
    }

    private static bool ContainsQueryable(Type type)
    {
        return typeof(IQueryable).IsAssignableFrom(type) || type.GetGenericArguments().Any(ContainsQueryable);
    }
}
