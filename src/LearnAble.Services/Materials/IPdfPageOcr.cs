namespace LearnAble.BE.Services.Materials;

public interface IPdfPageOcr
{
    Task<string> ReadPageAsync(byte[] pdf, int pageNumber, CancellationToken ct);
}
