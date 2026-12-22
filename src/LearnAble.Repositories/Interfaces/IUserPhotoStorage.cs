namespace LearnAble.BE.Repositories.Interfaces;

public interface IUserPhotoStorage : IQuestionImageStorage
{
    Task<byte[]> ReadPhotoAsync(string bucket, string key, CancellationToken ct) =>
        throw new NotSupportedException("Photo reading is unavailable.");
}
