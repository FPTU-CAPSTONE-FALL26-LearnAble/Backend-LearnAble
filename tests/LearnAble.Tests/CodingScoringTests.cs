using System.Text;
using LearnAble.BE.Services.Coding;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class CodingScoringTests
{
    [Theory]
    [InlineData("x\r\n", "x", true)]
    [InlineData("x\r\ny", "x\ny\n", true)]
    [InlineData("x\n\n", "x", false)]
    [InlineData(" x", "x", false)]
    [InlineData("x ", "x", false)]
    public void OutputNormalizesLineEndingsAndExactlyOneTrailingNewline(string actual, string expected, bool passes)
    {
        Assert.Equal(passes, CodingScoring.Matches(Encoding.UTF8.GetBytes(actual), expected));
    }

    [Fact]
    public void InvalidUtf8IsNotEquivalentToReplacementCharacter()
    {
        Assert.False(CodingScoring.Matches([0xff], "�"));
    }

    [Fact]
    public void WeightedScoreRoundsUsingExamConvention()
    {
        Assert.Equal(0.12m, CodingScoring.Score(1m, 1, 8));
        Assert.Equal(2.62m, CodingScoring.Score(7m, 3, 8));
    }
}
