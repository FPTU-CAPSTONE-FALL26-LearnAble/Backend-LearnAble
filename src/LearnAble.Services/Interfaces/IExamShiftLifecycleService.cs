using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;
public interface IExamShiftLifecycleService
{
    Task<SharedExamShiftDto> CreateAsync(SharedExamShiftRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<SharedShiftRoomPreviewDto>> PreviewAsync(SharedExamShiftRequest request, CancellationToken cancellationToken);
    Task<SharedExamShiftDto> UpdateAsync(
        Guid shiftId,
        SharedExamShiftRequest request,
        uint revision,
        CancellationToken cancellationToken
    );
    Task<SharedExamShiftDto> GetAsync(Guid shiftId, CancellationToken cancellationToken);
    Task<string> GetImageUrlAsync(Guid shiftId, CancellationToken cancellationToken);
    Task<SharedExamShiftDto> SetImageAsync(Guid shiftId, uint revision, string fileName, Stream content, CancellationToken cancellationToken);
    Task<SharedExamShiftDto> RemoveImageAsync(Guid shiftId, uint revision, CancellationToken cancellationToken);
    Task<ShiftPaperSelectionDto?> SelectionAsync(Guid shiftId, CancellationToken cancellationToken);
    Task<ShiftPaperSelectionDto> ReserveAsync(
        Guid shiftId,
        Guid operationId,
        uint revision,
        CancellationToken cancellationToken
    );
    Task<SharedExamShiftDto> ReleaseAsync(Guid shiftId, uint revision, CancellationToken cancellationToken);
    Task<SharedExamShiftDto> PublishAsync(Guid shiftId, uint revision, CancellationToken cancellationToken);
    Task<SharedExamShiftDto> OpenAsync(Guid shiftId, uint revision, CancellationToken cancellationToken);
    Task<SharedExamShiftDto> EndEarlyAsync(Guid shiftId, uint revision, CancellationToken cancellationToken);
    Task<SharedExamShiftDto> CancelAsync(Guid shiftId, uint revision, CancellationToken cancellationToken);
}
