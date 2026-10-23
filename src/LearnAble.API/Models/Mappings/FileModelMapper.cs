using LearnAble.BE.Services.DTOs;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.Materials;

namespace LearnAble.BE.API.Models.Mappings;

public static class FileModelMapper
{
    public static AudioFileResponseModel ToResponseModel(this AudioFileDto audio)
    {
        return new(audio.AudioId, audio.OriginalFileName, audio.ContentType, audio.SizeBytes, audio.UploadedAt);
    }

    public static AudioPlaybackResponseModel ToResponseModel(this AudioPlaybackDto playback)
    {
        return new(playback.Audio.ToResponseModel(), playback.Url, playback.ExpiresAt);
    }

    public static MaterialFileLinkResponseModel ToResponseModel(this MaterialFileLink link)
    {
        return new(link.Url, link.ExpiresAt);
    }
}
