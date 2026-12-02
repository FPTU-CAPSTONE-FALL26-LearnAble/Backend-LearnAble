using System.Text;
using System.Text.RegularExpressions;

namespace LearnAble.BE.Services.Materials;

public sealed record MaterialTextChunk(int PageNumber, string Content);

public static class MaterialTextChunker
{
    public static IReadOnlyList<MaterialTextChunk> Split(IReadOnlyList<string> pages, int size, int overlap, int maximum)
    {
        if (size is < 200 or > 4000 || overlap < 0 || overlap >= size / 2 || maximum < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(size));
        }
        var result = new List<MaterialTextChunk>();
        for (var page = 0; page < pages.Count; page++)
        {
            var text = Regex.Replace(pages[page].Normalize(NormalizationForm.FormC), @"[\s\x00-\x1f]+", " ",
                RegexOptions.None, TimeSpan.FromSeconds(2)).Trim();
            for (var start = 0; start < text.Length;)
            {
                var end = Math.Min(start + size, text.Length);
                if (end < text.Length)
                {
                    var boundary = text.LastIndexOf(' ', end - 1, end - start);
                    if (boundary > start + size / 2) { end = boundary; }
                    if (char.IsHighSurrogate(text[end - 1])) { end--; }
                }
                var content = text[start..end].Trim();
                if (content.Length > 0)
                {
                    if (result.Count >= maximum)
                    {
                        throw new Exceptions.InvalidRequestException("Document exceeds the configured indexing chunk limit. Split it into smaller documents.");
                    }
                    result.Add(new(page + 1, content));
                }
                if (end == text.Length) { break; }
                var next = Math.Max(start + 1, end - overlap);
                if (char.IsLowSurrogate(text[next])) { next++; }
                start = next;
            }
        }
        return result;
    }
}
