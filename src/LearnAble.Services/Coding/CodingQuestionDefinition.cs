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
    IReadOnlyList<CodingTestCase> TestCases, IReadOnlyDictionary<string, string>? StarterCodes = null);

public sealed record CodingExample(string Input, string ExpectedOutput);

public sealed record CodingQuestionView(string LanguageCode, string StarterCode, string InputDescription,
    string OutputDescription, string Constraints, decimal CpuSeconds, decimal WallSeconds, int MemoryKb,
    IReadOnlyList<CodingExample> Examples, IReadOnlyDictionary<string, string> StarterCodes,
    LearnAble.BE.Services.DTOs.AttemptPlaybackDto? InputAudio = null,
    LearnAble.BE.Services.DTOs.AttemptPlaybackDto? OutputAudio = null);

public static class CodingQuestionRules
{
    public const int MaxSourceCharacters = 16_384;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static bool IsValid(CodingQuestionDefinition? definition)
    {
        return definition is not null &&
            definition.InputDescription is { Length: > 0 and <= 4000 } &&
            definition.OutputDescription is { Length: > 0 and <= 4000 } &&
            definition.Constraints is { Length: <= 4000 } &&
            definition.StarterCode is { Length: <= MaxSourceCharacters } &&
            HasValidLanguages(definition) &&
            definition.CpuSeconds is > 0 and <= 2 &&
            definition.WallSeconds >= definition.CpuSeconds && definition.WallSeconds <= 5 &&
            definition.MemoryKb is > 0 and <= 128000 &&
            definition.TestCases is { Count: >= 2 and <= 20 } &&
            definition.TestCases.All(IsValidCase) &&
            definition.TestCases.Any(test => test.IsPublic) &&
            definition.TestCases.Any(test => !test.IsPublic);
    }

    public static bool IsValidSource(string? languageCode, string? source) =>
        languageCode is not null && CodingLanguageRegistry.Catalog.ContainsKey(languageCode) && source is { Length: <= MaxSourceCharacters } && !source.Contains('\0');

    public static IReadOnlyDictionary<string, string> Languages(CodingQuestionDefinition definition) =>
        definition.StarterCodes ?? new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CodingLanguageRegistry.Python3] = definition.StarterCode
        };

    public static bool Allows(CodingQuestionDefinition? definition, string? languageCode) =>
        definition is not null && languageCode is not null &&
        (definition.StarterCodes?.ContainsKey(languageCode) ?? languageCode == CodingLanguageRegistry.Python3);

    private static bool HasValidLanguages(CodingQuestionDefinition definition)
    {
        var languages = Languages(definition);
        return languages.Count > 0 && languages.Count <= CodingLanguageRegistry.Catalog.Count &&
            languages.All(pair => IsValidSource(pair.Key, pair.Value)) &&
            (!languages.ContainsKey(CodingLanguageRegistry.Sqlite) || languages.Count == 1);
    }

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

        var languages = Languages(definition);
        var preferred = languages.ContainsKey(CodingLanguageRegistry.Python3)
            ? CodingLanguageRegistry.Python3 : languages.Keys.Order(StringComparer.Ordinal).First();
        return new CodingQuestionView(preferred, languages[preferred], definition.InputDescription,
            definition.OutputDescription, definition.Constraints, definition.CpuSeconds, definition.WallSeconds,
            definition.MemoryKb, definition.TestCases.Where(test => test.IsPublic)
                .Select(test => new CodingExample(test.Input, test.ExpectedOutput)).ToList(), languages);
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
