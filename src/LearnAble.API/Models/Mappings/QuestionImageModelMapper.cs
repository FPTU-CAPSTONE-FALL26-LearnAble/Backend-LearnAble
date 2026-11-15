using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class QuestionImageModelMapper
{
    public static QuestionImagesResponseModel ToResponseModel(this QuestionImagesDto dto)
    {
        return new(dto.QuestionId, dto.Revision, dto.Images.Select(image => new QuestionImageResponseModel(image.ImageId,
            image.OriginalFileName, image.ContentType, image.SizeBytes, image.Width, image.Height, image.Description,
            image.DisplayOrder, image.CreatedAt, image.UpdatedAt, image.Url, image.ExpiresAt)).ToList());
    }
}
