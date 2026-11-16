using System.Security.Cryptography;

namespace LearnAble.BE.Repositories.Storage;

public sealed class ExamSealingSettings
{
    // Preserve existing deployments; ServerKey must be selected explicitly.
    public string Provider { get; set; } = "Kms";
    public string KmsKeyId { get; set; } = "";
    public string ActiveKeyId { get; set; } = "";
    public Dictionary<string, string> Keys { get; set; } = new(StringComparer.Ordinal);

    public static bool ValidKeyId(string id) => id.Length is > 0 and <= 64 &&
        id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public bool IsValid()
    {
        if (Provider is not ("Kms" or "ServerKey"))
        {
            return false;
        }
        foreach (var (id, value) in Keys)
        {
            if (!ValidKeyId(id) || !ValidKey(value))
            {
                return false;
            }
        }
        return Provider != "ServerKey" || (ValidKeyId(ActiveKeyId) && Keys.ContainsKey(ActiveKeyId));
    }

    private static bool ValidKey(string value)
    {
        Span<byte> bytes = stackalloc byte[32];
        try
        {
            return Convert.TryFromBase64String(value, bytes, out var written) && written == 32;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }
}
