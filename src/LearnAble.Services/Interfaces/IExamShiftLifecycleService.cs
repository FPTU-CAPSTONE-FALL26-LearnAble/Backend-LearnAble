using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.Services.Interfaces;
public interface IExamShiftLifecycleService
{
    Task<SharedExamShiftDto> CreateAsync(SharedExamShiftRequest request, CancellationToken ct);
    Task<IReadOnlyList<SharedShiftRoomPreviewDto>> PreviewAsync(SharedExamShiftRequest request, CancellationToken ct);
    Task<SharedExamShiftDto> UpdateAsync(Guid shiftId, SharedExamShiftRequest request, uint revision, CancellationToken ct);
    Task<SharedExamShiftDto> GetAsync(Guid shiftId, CancellationToken ct);
    Task<ShiftPaperSelectionDto?> SelectionAsync(Guid shiftId, CancellationToken ct);
    Task<ShiftPaperSelectionDto> ReserveAsync(Guid shiftId, Guid operationId, uint revision, CancellationToken ct);
    Task<SharedExamShiftDto> ReleaseAsync(Guid shiftId, uint revision, CancellationToken ct);
    Task<SharedExamShiftDto> PublishAsync(Guid shiftId, uint revision, CancellationToken ct);
    Task<SharedExamShiftDto> OpenAsync(Guid shiftId, uint revision, CancellationToken ct);
    Task<SharedExamShiftDto> CancelAsync(Guid shiftId, uint revision, CancellationToken ct);
}
