namespace LearnAble.BE.Services.Materials;

public interface IImageOcr
{
    Task<string> ReadImageAsync(byte[] image, CancellationToken ct);
}
