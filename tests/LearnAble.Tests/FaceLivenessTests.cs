using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class FaceLivenessTests
{
    private sealed class Host(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    [Theory]
    [InlineData("Production", false)]
    [InlineData("Production", true)]
    [InlineData("Staging", true)]
    public async Task MissingModelsNeverBypassLivenessOutsideDevelopment(string environment, bool demo)
    {
        var settings = new FaceSignInSettings { AllowUnverifiedLivenessInDevelopment = demo, LivenessCalibrationApproved = true, LivenessThreshold = .8 };
        using var checker = new FaceLivenessChecker(Options.Create(settings), new Host(environment), NullLogger<FaceLivenessChecker>.Instance);
        Assert.False(checker.Available);
        Assert.Equal(FaceLivenessResult.Unavailable, (await checker.AssessAsync([[1], [2], [3]], default)).Result);
    }
    [Fact]
    public async Task DevelopmentBypassIsOnlyForExplicitUnconfiguredDemo()
    {
        var settings = new FaceSignInSettings { AllowUnverifiedLivenessInDevelopment = true };
        using var checker = new FaceLivenessChecker(Options.Create(settings), new Host("Development"), NullLogger<FaceLivenessChecker>.Instance);
        Assert.Equal(FaceLivenessResult.NotChecked, await checker.CheckAsync([], default));
        settings.LivenessModelPath = "missing-configured-model.onnx";
        Assert.Equal(FaceLivenessResult.Unavailable, await checker.CheckAsync([], default));
    }
    [Fact]
    public void ClassProbabilityIsStableAndMedianDoesNotLetOneOutlierDominate()
    {
        Assert.InRange(FaceLivenessChecker.LiveProbability([1000, 1005, 999]), .99, 1);
        Assert.InRange(FaceLivenessChecker.LiveProbability([1005, 1000, 999]), 0, .01);
        Assert.Equal(.2, FaceLivenessChecker.Median([.1, .2, .99]));
        Assert.Equal(.25, FaceLivenessChecker.Median([.1, .2, .3, .99]));
        Assert.Throws<InvalidOperationException>(() => FaceLivenessChecker.LiveProbability([float.NaN, 1, 2]));
        Assert.Throws<InvalidOperationException>(() => FaceLivenessChecker.Median([]));
    }
    [Fact]
    public void ContextCropIncludesSurroundingsAndStaysInsideImage()
    {
        var crop = FaceLivenessChecker.ContextBox(640, 480, 200, 100, 100, 100);
        Assert.True(crop.Width >= 270 && crop.Height >= 270);
        Assert.True(crop.X < 200 && crop.Y < 100);
        var edge = FaceLivenessChecker.ContextBox(640, 480, 0, 0, 100, 100);
        Assert.Equal(0, edge.X); Assert.Equal(0, edge.Y);
        Assert.InRange(edge.Right, 1, 640); Assert.InRange(edge.Bottom, 1, 480);
    }
    [Fact]
    public void WebNeedsExplicitThresholdsAndProductionCalibrationDefaultsToUnapproved()
    {
        var settings = new FaceSignInSettings();
        Assert.True(settings.IsValid()); Assert.False(settings.LivenessCalibrationApproved);
        settings.Web.Enabled = true; Assert.False(settings.IsValid());
        settings.Web.Threshold = .7; settings.Web.Margin = .2; Assert.True(settings.IsValid());
        settings.Web.Threshold = double.NaN; Assert.False(settings.IsValid());
    }
}
