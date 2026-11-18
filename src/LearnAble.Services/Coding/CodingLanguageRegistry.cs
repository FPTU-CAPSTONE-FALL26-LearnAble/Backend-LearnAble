using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Coding;

public sealed class CodingLanguageRegistry(IOptions<Judge0Settings> options)
{
    public async Task<int> PythonIdAsync(IJudge0Client judge, CancellationToken token)
    {
        var languages = await judge.GetLanguagesAsync(token);
        var matches = languages.Where(language =>
            string.Equals(language.Name, options.Value.PythonLanguageName, StringComparison.Ordinal)).ToList();
        if (matches.Count != 1)
        {
            throw new Judge0Exception(Judge0Failure.InvalidResponse);
        }

        return matches[0].Id;
    }
}
