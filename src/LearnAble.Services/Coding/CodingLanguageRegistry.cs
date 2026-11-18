using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Coding;

public sealed class CodingLanguageRegistry(IOptions<Judge0Settings> options)
{
    public const string Python3 = "python3";
    public const string Sqlite = "sql-sqlite-3.27.2";

    internal static IReadOnlyDictionary<string, string> Catalog { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [Python3] = "Python (3.8.1)",
        ["python2"] = "Python (2.7.17)",
        ["cpp-gcc-7.4.0"] = "C++ (GCC 7.4.0)",
        ["cpp-gcc-8.3.0"] = "C++ (GCC 8.3.0)",
        ["cpp-gcc-9.2.0"] = "C++ (GCC 9.2.0)",
        ["cpp-clang-7.0.1"] = "C++ (Clang 7.0.1)",
        ["c-gcc-7.4.0"] = "C (GCC 7.4.0)",
        ["c-gcc-8.3.0"] = "C (GCC 8.3.0)",
        ["c-gcc-9.2.0"] = "C (GCC 9.2.0)",
        ["c-clang-7.0.1"] = "C (Clang 7.0.1)",
        ["java-openjdk-13.0.1"] = "Java (OpenJDK 13.0.1)",
        ["csharp-mono-6.6.0.161"] = "C# (Mono 6.6.0.161)",
        ["javascript-node-12.14.0"] = "JavaScript (Node.js 12.14.0)",
        ["typescript-3.7.4"] = "TypeScript (3.7.4)",
        ["go-1.13.5"] = "Go (1.13.5)",
        ["rust-1.40.0"] = "Rust (1.40.0)",
        ["kotlin-1.3.70"] = "Kotlin (1.3.70)",
        ["swift-5.2.3"] = "Swift (5.2.3)",
        ["php-7.4.1"] = "PHP (7.4.1)",
        ["ruby-2.7.0"] = "Ruby (2.7.0)",
        [Sqlite] = "SQL (SQLite 3.27.2)",
        ["bash-5.0.0"] = "Bash (5.0.0)"
    };

    public async Task<IReadOnlyDictionary<string, int>> AvailableAsync(IJudge0Client judge, CancellationToken token)
    {
        if (!options.Value.Enabled)
        {
            return new Dictionary<string, int>();
        }

        var ids = (await judge.GetLanguagesAsync(token)).ToLookup(language => language.Name, StringComparer.Ordinal);
        var available = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (code, name) in Catalog)
        {
            var configuredName = code == Python3 && !string.IsNullOrWhiteSpace(options.Value.PythonLanguageName)
                ? options.Value.PythonLanguageName : name;
            var matches = ids[configuredName].Take(2).ToList();
            if (matches.Count == 1)
            {
                available.Add(code, matches[0].Id);
            }
        }

        return available;
    }

    public async Task<int> ResolveAsync(string languageCode, IJudge0Client judge, CancellationToken token)
    {
        var available = await AvailableAsync(judge, token);
        return available.TryGetValue(languageCode, out var id) ? id : throw new Judge0Exception(Judge0Failure.InvalidResponse);
    }
}
