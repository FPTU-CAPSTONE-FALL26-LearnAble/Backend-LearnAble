using System.Security.Cryptography;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Extensions;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ServerExamKeyProtectorTests
{
    private static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private static ExamSealingSettings Settings(string? key = null) => new()
    {
        Provider = "ServerKey", ActiveKeyId = "v1", Keys = new(StringComparer.Ordinal) { ["v1"] = key ?? NewKey() }
    };
    private static ServerExamKeyProtector Server(ExamSealingSettings settings) => new(Options.Create(settings));

    [Fact]
    public async Task Fresh_Data_Keys_And_Nonces_Roundtrip_After_Restart()
    {
        var settings = Settings();
        var writer = Server(settings);
        var first = await writer.GenerateAsync("school/version", default);
        var second = await writer.GenerateAsync("school/version", default);
        Assert.Equal("serverkey:v1", first.KeyId);
        Assert.Equal(32, first.Plaintext.Length);
        Assert.NotEqual(first.Plaintext, second.Plaintext);
        Assert.NotEqual(first.Wrapped, second.Wrapped);
        Assert.Equal(first.Plaintext, await Server(Settings(settings.Keys["v1"])).UnwrapAsync(first.KeyId, first.Wrapped, "school/version", default));
    }

    [Fact]
    public async Task Tampering_Wrong_Key_And_Context_Are_Rejected()
    {
        var settings = Settings();
        var server = Server(settings);
        var key = await server.GenerateAsync("school/version-1", default);
        await Assert.ThrowsAsync<AuthenticationTagMismatchException>(() => server.UnwrapAsync(key.KeyId, key.Wrapped, "school/version-2", default));
        await Assert.ThrowsAsync<AuthenticationTagMismatchException>(() => Server(Settings()).UnwrapAsync(key.KeyId, key.Wrapped, "school/version-1", default));
        settings.Keys["same-material"] = settings.Keys["v1"];
        await Assert.ThrowsAsync<AuthenticationTagMismatchException>(() => server.UnwrapAsync("serverkey:same-material", key.Wrapped, "school/version-1", default));
        foreach (var index in new[] { 1, 13, 29 })
        {
            var damaged = key.Wrapped.ToArray();
            damaged[index] ^= 1;
            await Assert.ThrowsAsync<AuthenticationTagMismatchException>(() => server.UnwrapAsync(key.KeyId, damaged, "school/version-1", default));
        }
        var invalidVersion = key.Wrapped.ToArray();
        invalidVersion[0] = 2;
        await Assert.ThrowsAsync<CryptographicException>(() => server.UnwrapAsync(key.KeyId, invalidVersion, "school/version-1", default));
        await Assert.ThrowsAsync<CryptographicException>(() => server.UnwrapAsync(key.KeyId, key.Wrapped[..^1], "school/version-1", default));
        await Assert.ThrowsAsync<CryptographicException>(() => server.UnwrapAsync("kms", key.Wrapped, "school/version-1", default));
    }

    [Fact]
    public async Task Rotation_Preserves_Old_Packages_And_Missing_Old_Key_Fails_Without_Fallback()
    {
        var oldSettings = Settings();
        var oldCipher = new ExamPackageCipher(Server(oldSettings));
        var plaintext = "questions and reference answers"u8.ToArray();
        var oldPackage = await oldCipher.EncryptAsync(plaintext, "school/version", default);
        var rotated = Settings(oldSettings.Keys["v1"]);
        rotated.Keys["v2"] = NewKey();
        rotated.ActiveKeyId = "v2";
        var kms = new Mock<IExamKeyProtector>(MockBehavior.Strict);
        var cipher = new ExamPackageCipher(new ConfiguredExamKeyProtector(Options.Create(rotated), kms.Object, Server(rotated)));
        Assert.Equal(plaintext, await cipher.DecryptAsync(oldPackage, "school/version", default));
        var next = await cipher.EncryptAsync(plaintext, "school/version-next", default);
        Assert.Equal("serverkey:v2", next.KeyId);
        Assert.Equal(plaintext, await cipher.DecryptAsync(next, "school/version-next", default));
        rotated.Keys.Remove("v1");
        await Assert.ThrowsAsync<FileStorageException>(() => cipher.DecryptAsync(oldPackage, "school/version", default));
        kms.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("ServerKey")]
    [InlineData("Kms")]
    public async Task Read_Routes_By_Persisted_Identity_Independently_Of_Write_Provider(string provider)
    {
        var options = Settings();
        options.Provider = provider;
        var kms = new Mock<IExamKeyProtector>(MockBehavior.Strict);
        var expected = RandomNumberGenerator.GetBytes(32);
        var wrapped = new byte[] { 1, 2, 3 };
        const string kmsId = "arn:aws:kms:ap-southeast-2:123456789012:key/test";
        kms.Setup(x => x.UnwrapAsync(kmsId, wrapped, "context", default)).ReturnsAsync(expected);
        kms.Setup(x => x.GenerateAsync("context", default)).ReturnsAsync((expected, wrapped, kmsId));
        var router = new ConfiguredExamKeyProtector(Options.Create(options), kms.Object, Server(options));
        Assert.Equal(expected, await router.UnwrapAsync(kmsId, wrapped, "context", default));
        var local = await Server(options).GenerateAsync("context", default);
        Assert.Equal(local.Plaintext, await router.UnwrapAsync(local.KeyId, local.Wrapped, "context", default));
        var generated = await router.GenerateAsync("context", default);
        Assert.Equal(provider == "Kms" ? kmsId : "serverkey:v1", generated.KeyId);
        kms.Verify(x => x.GenerateAsync("context", default), provider == "Kms" ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task Canceled_Operations_Do_Not_Generate_Or_Unwrap_Keys()
    {
        var server = Server(Settings());
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => server.GenerateAsync("context", canceled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => server.UnwrapAsync("serverkey:v1", [], "context", canceled.Token));
    }

    [Theory]
    [InlineData("missing-active")]
    [InlineData("unknown-provider")]
    [InlineData("invalid-base64")]
    [InlineData("short-key")]
    [InlineData("long-key")]
    [InlineData("invalid-id")]
    [InlineData("invalid-retained-key")]
    public void Invalid_Configuration_Is_Rejected_Without_Exposing_Key_Material(string problem)
    {
        var values = Configuration();
        switch (problem)
        {
            case "missing-active": values["ExamSealing:ActiveKeyId"] = "missing"; break;
            case "unknown-provider": values["ExamSealing:Provider"] = "Automatic"; break;
            case "invalid-base64": values["ExamSealing:Keys:v1"] = "INVALID-SECRET-DO-NOT-ECHO"; break;
            case "short-key": values["ExamSealing:Keys:v1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(31)); break;
            case "long-key": values["ExamSealing:Keys:v1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(33)); break;
            case "invalid-id": values["ExamSealing:Keys:bad.id"] = NewKey(); break;
            case "invalid-retained-key": values["ExamSealing:Keys:v2"] = "INVALID-SECRET-DO-NOT-ECHO"; break;
        }
        using var services = Services(values);
        var failure = Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<IStartupValidator>().Validate());
        Assert.DoesNotContain(values["ExamSealing:Keys:v1"]!, failure.Message);
        Assert.DoesNotContain("INVALID-SECRET-DO-NOT-ECHO", failure.Message);
    }

    [Fact]
    public async Task Dependency_Injection_Binds_Keyring_And_Server_Mode_Requires_No_Aws_Client()
    {
        var values = Configuration();
        values["ExamSealing:Keys:v2"] = ""; // Empty optional Compose key slot is ignored.
        using var services = Services(values);
        services.GetRequiredService<IStartupValidator>().Validate();
        var cipher = services.GetRequiredService<IExamPackageCipher>();
        var plaintext = "sealed exam"u8.ToArray();
        var package = await cipher.EncryptAsync(plaintext, "university/version", default);
        Assert.Equal("serverkey:v1", package.KeyId);
        Assert.Equal(plaintext, await cipher.DecryptAsync(package, "university/version", default));
        values.Remove("ExamSealing:Provider");
        values.Remove("ExamSealing:ActiveKeyId");
        values.Remove("ExamSealing:Keys:v1");
        using var legacy = Services(values);
        legacy.GetRequiredService<IStartupValidator>().Validate();
        Assert.Equal("Kms", legacy.GetRequiredService<IOptions<ExamSealingSettings>>().Value.Provider);
    }

    private static Dictionary<string, string?> Configuration() => new()
    {
        ["DB_HOST"] = "localhost", ["DB_PORT"] = "5432", ["DB_NAME"] = "configuration-test", ["DB_USER"] = "configuration-test",
        ["ExamSealing:Provider"] = "ServerKey", ["ExamSealing:ActiveKeyId"] = "v1", ["ExamSealing:Keys:v1"] = NewKey()
    };

    private static ServiceProvider Services(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLearnAbleRepositories(configuration);
        return services.BuildServiceProvider();
    }
}
