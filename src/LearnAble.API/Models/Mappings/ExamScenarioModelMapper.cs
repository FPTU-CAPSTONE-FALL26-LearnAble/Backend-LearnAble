using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.API.Models.Mappings;

public static class ExamScenarioModelMapper
{
    public static ExamScenarioResponseModel? ToResponseModel(this ExamScenarioView? dto) => dto is null ? null :
        new(dto.Content, dto.Instructions, dto.PreserveQuestionOrder, MapAudio(dto.Audio));
    public static ExamScenarioAudioResponseModel ToResponseModel(this ExamScenarioAudioDto dto) =>
        new(dto.Status, dto.ErrorCode, MapAudio(dto.Audio), dto.ProcessingMode, dto.JobId, dto.WaitingReason, dto.LeaseExpiresAt);
    private static PlaybackResponseModel? MapAudio(AttemptPlaybackDto? audio) =>
        audio is null ? null : new(audio.Url, audio.ExpiresAt);
}
