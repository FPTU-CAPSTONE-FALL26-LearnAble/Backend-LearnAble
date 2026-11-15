using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IQuestionImageService
{
    Task<QuestionImagesDto> GetAsync(Guid questionId, CancellationToken cancellationToken);
    Task<QuestionImagesDto> UploadAsync(Guid questionId, Guid expectedRevision, string fileName, Stream content, string description, CancellationToken cancellationToken);
    Task<QuestionImagesDto> DescribeAsync(Guid questionId, Guid imageId, Guid expectedRevision, string description, CancellationToken cancellationToken);
    Task<QuestionImagesDto> ReorderAsync(Guid questionId, Guid expectedRevision, IReadOnlyList<Guid> imageIds, CancellationToken cancellationToken);
    Task<QuestionImagesDto> DeleteAsync(Guid questionId, Guid imageId, Guid expectedRevision, CancellationToken cancellationToken);
}
