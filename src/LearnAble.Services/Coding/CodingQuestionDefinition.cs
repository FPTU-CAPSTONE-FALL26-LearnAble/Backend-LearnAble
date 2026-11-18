using System.Text;
using System.Text.Json;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Coding;

public sealed record CodingTestCase(string Input, string ExpectedOutput, int Weight, bool IsPublic);

public sealed record CodingQuestionDefinition(
    string InputDescription,
    string OutputDescription,
    string Constraints,
    string StarterCode,
    decimal CpuSeconds,
    decimal WallSeconds,
    int MemoryKb,
    IReadOnlyList<CodingTestCase> TestCases);

public sealed record CodingExample(string Input, string ExpectedOutput);

public sealed record CodingQuestionView(string LanguageCode, string StarterCode, string InputDescription,
    string OutputDescription, string Constraints, decimal CpuSeconds, decimal WallSeconds, int MemoryKb,
    IReadOnlyList<CodingExample> Examples);

public static class CodingQuestionRules
{
    public const string LanguageCode = "python3";
    public const int MaxSourceCharacters = 16_384;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static bool IsValid(CodingQuestionDefinition? definition)
    {
        return definition is not null &&
            definition.InputDescription is { Length: > 0 and <= 4000 } &&
            definition.OutputDescription is { Length: > 0 and <= 4000 } &&
            definition.Constraints is { Length: <= 4000 } &&
            definition.StarterCode is { Length: <= MaxSourceCharacters } &&
            definition.CpuSeconds is > 0 and <= 2 &&
            definition.WallSeconds >= definition.CpuSeconds && definition.WallSeconds <= 5 &&
            definition.MemoryKb is > 0 and <= 128000 &&
            definition.TestCases is { Count: >= 2 and <= 20 } &&
            definition.TestCases.All(IsValidCase) &&
            definition.TestCases.Any(test => test.IsPublic) &&
            definition.TestCases.Any(test => !test.IsPublic);
    }

    public static bool IsValidSource(string? languageCode, string? source) =>
        languageCode == LanguageCode && source is { Length: <= MaxSourceCharacters } && !source.Contains('\0');

    public static CodingQuestionDefinition? Read(string? json) =>
        json is null ? null : JsonSerializer.Deserialize<CodingQuestionDefinition>(json, Json);

    public static string Write(CodingQuestionDefinition definition)
    {
        if (!IsValid(definition))
        {
            throw new InvalidRequestException("Invalid Coding settings. Provide public and hidden tests within the supported limits.");
        }

        return JsonSerializer.Serialize(definition, Json);
    }

    public static CodingQuestionView? Project(CodingQuestionDefinition? definition)
    {
        if (definition is null)
        {
            return null;
        }

        return new CodingQuestionView(LanguageCode, definition.StarterCode, definition.InputDescription,
            definition.OutputDescription, definition.Constraints, definition.CpuSeconds, definition.WallSeconds,
            definition.MemoryKb, definition.TestCases.Where(test => test.IsPublic)
                .Select(test => new CodingExample(test.Input, test.ExpectedOutput)).ToList());
    }

    private static bool IsValidCase(CodingTestCase? test) =>
        test is not null && test.Weight is >= 1 and <= 10_000 &&
        test.Input is { Length: <= 8192 } && test.ExpectedOutput is { Length: <= 8192 } &&
        !test.Input.Contains('\0') && !test.ExpectedOutput.Contains('\0');
}

public static class CodingScoring
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static bool Matches(byte[]? output, string expected)
    {
        try
        {
            var actual = output is null ? string.Empty : StrictUtf8.GetString(output);
            return string.Equals(Normalize(actual), Normalize(expected), StringComparison.Ordinal);
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }

    public static decimal Score(decimal maxScore, int passedWeight, int totalWeight) =>
        decimal.Round(maxScore * passedWeight / totalWeight, 2, MidpointRounding.ToEven);

    private static string Normalize(string output)
    {
        var normalized = output.Replace("\r\n", "\n", StringComparison.Ordinal);
        return normalized.EndsWith('\n') ? normalized[..^1] : normalized;
    }
}
