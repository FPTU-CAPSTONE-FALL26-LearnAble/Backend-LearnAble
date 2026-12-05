using System.IO.Compression;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Questions;
using LearnAble.BE.Services.Settings;

namespace LearnAble.BE.Services.Implementations;

public static class AccountImportPhotoArchive
{
    private static AccountImportException Invalid(string code, string message) => new(AccountImportErrorKind.InvalidRequest, code, message);
    public static Task<NormalizedQuestionImage> ImageAsync(string name, Stream stream, CancellationToken ct)
    {
        if (Path.GetExtension(name).ToLowerInvariant() is not (".jpg" or ".jpeg" or ".png"))
        { throw Invalid("INVALID_PHOTO_FORMAT", "Student photos must be JPEG or PNG."); }
        return QuestionImageUpload.ReadAsync(name, stream, ct);
    }
    public static async Task<Dictionary<int, NormalizedQuestionImage>> ReadAsync(Stream? input, string role,
        IReadOnlyList<AccountImportInputRow> rows, CancellationToken ct)
    {
        var result = new Dictionary<int, NormalizedQuestionImage>();
        if (input is null) { return result; }
        if (role != "Student") { throw Invalid("PHOTOS_STUDENT_ONLY", "Photos ZIP is supported only for Student imports."); }
        using var buffer = new MemoryStream();
        var chunk = new byte[81920]; int count;
        while ((count = await input.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + count > StudentPhotoSettings.MaximumZipBytes) { throw Invalid("PHOTOS_ZIP_TOO_LARGE", "Photos ZIP must not exceed 50 MB."); }
            await buffer.WriteAsync(chunk.AsMemory(0, count), ct);
        }
        buffer.Position = 0;
        try
        {
            using var archive = new ZipArchive(buffer, ZipArchiveMode.Read);
            if (archive.Entries.Count > AccountImportWorkbook.MaxRows + 1) { throw Invalid("TOO_MANY_PHOTOS", "Use at most 1000 photos."); }
            var matched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            long normalizedTotal = 0;
            foreach (var entry in archive.Entries)
            {
                ct.ThrowIfCancellationRequested();
                var path = entry.FullName;
                if (path.Contains('\\') || path.StartsWith('/') || path.Contains(':') || path.Split('/').Any(x => x is "." or "..") ||
                    ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                { throw Invalid("INVALID_PHOTO_PATH", "ZIP contains an invalid path or link."); }
                if (path.EndsWith('/')) { continue; }
                total += entry.Length;
                if (entry.Length > 5 * 1024 * 1024 || total > StudentPhotoSettings.MaximumExpandedBytes)
                { throw Invalid("PHOTOS_EXPANDED_TOO_LARGE", "Photos must be at most 5 MB each and 200 MB in total after extraction."); }
                var code = Path.GetFileNameWithoutExtension(entry.Name).Trim();
                if (!matched.Add(code)) { throw Invalid("DUPLICATE_PHOTO", $"More than one photo matches student code {code}."); }
                var matches = rows.Where(x => x.Values.GetValueOrDefault("UserCode", "").Trim().Equals(code, StringComparison.OrdinalIgnoreCase)).ToList();
                if (matches.Count == 0) { throw Invalid("UNMATCHED_PHOTO", $"No Excel row matches photo {entry.Name}."); }
                if (matches.Count != 1) { continue; } // Duplicate Excel codes already invalidate those rows.
                using var content = entry.Open();
                try
                {
                    var image = await ImageAsync(entry.Name, content, ct);
                    normalizedTotal += image.Content.LongLength;
                    if (normalizedTotal > StudentPhotoSettings.MaximumExpandedBytes) { throw Invalid("PHOTOS_EXPANDED_TOO_LARGE", "Normalized photos exceed 200 MB."); }
                    result.Add(matches[0].RowNumber, image);
                }
                catch (QuestionImageException error) { matches[0].Errors.Add(new("Photo", error.Code)); }
                catch (AccountImportException error) { matches[0].Errors.Add(new("Photo", error.Code)); }
            }
        }
        catch (InvalidDataException) { throw Invalid("INVALID_PHOTOS_ZIP", "The photos archive is invalid or unsupported."); }
        return result;
    }
}
