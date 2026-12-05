namespace LearnAble.BE.Services.Email;

public static class CredentialEmailLogo
{
    private static readonly Lazy<byte[]> Bytes = new(() =>
    {
        using var input = typeof(CredentialEmailLogo).Assembly.GetManifestResourceStream("LearnAble.Email.Logo.png")
            ?? throw new InvalidOperationException("The embedded LearnAble email logo is missing.");
        using var output = new MemoryStream(); input.CopyTo(output); return output.ToArray();
    });
    public static MemoryStream Open() => new(Bytes.Value, writable: false);
}
