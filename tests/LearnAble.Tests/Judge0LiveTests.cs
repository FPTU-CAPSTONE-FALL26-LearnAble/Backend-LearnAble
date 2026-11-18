using LearnAble.BE.Services.Extensions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class Judge0LiveFactAttribute : FactAttribute
{
    public Judge0LiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("LEARNABLE_JUDGE0_LIVE_TEST") != "true" ||
            Environment.GetEnvironmentVariable("Judge0__Enabled") != "true" ||
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("Judge0__PythonLanguageName")) ||
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("Judge0__BaseUrl")) ||
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("Judge0__AuthToken")))
        {
            Skip = "Provide the Judge0 connection through environment configuration and explicitly opt in.";
        }
    }
}

public sealed class Judge0LiveTests
{
    [Judge0LiveFact]
    public async Task ConfiguredJudgeReturnsLanguagesOverAuthenticatedHttps()
    {
        var configuration = new ConfigurationBuilder().AddEnvironmentVariables().Build();
        var services = new ServiceCollection();
        services.AddLearnAbleJudge0(configuration);
        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IJudge0Client>();
        var languages = await client.GetLanguagesAsync(CancellationToken.None);

        Assert.NotEmpty(languages);
        Assert.All(languages, language => Assert.True(language.Id > 0));
    }
}
