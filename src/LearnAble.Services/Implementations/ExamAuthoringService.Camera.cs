using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exams;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamAuthoringService
{
    public async Task<ExamSubjectDto> UpdateCameraPolicyAsync(
        Guid id,
        ExamCameraPolicyRequest request,
        uint? expectedRevision,
        Guid actor,
        CancellationToken cancellationToken
    )
    {
        Require(Enum.IsDefined(request.CameraUnavailablePolicy), "Invalid camera unavailable policy.");
        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var entity = await GetSubjectAsync(id, true, cancellationToken);
        EnsureRevision(expectedRevision, entity.RowVersion);
        Require(entity.Purpose != "Practice" || !request.CameraRequired, "Practice does not require camera invigilation.");
        Require(!entity.RequiresSealing || !await _repository.HasPublishedPapersAsync(id, cancellationToken), "Sealed exam settings are immutable.", ExamError.Conflict);
        Require(entity.Status != ExamSubjectStatus.Archived, "Exam is archived.", ExamError.Conflict);
        Require(!await _repository.HasStartedSchedulesAsync(id, DateTimeOffset.UtcNow, cancellationToken), "Camera settings cannot change after a non-cancelled exam shift has started or a room has opened.", ExamError.Conflict);
        if (ExamCameraPolicy.RequiresCameraSeat(request.CameraRequired, LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.CameraUnavailablePolicy)))
        {
            Require(!await _repository.HasAssignedSeatsWithoutCameraAsync(id, cancellationToken), "An enrolled student has a seat without a camera. Resolve the seat allocation before requiring the Block policy.", ExamError.Conflict);
        }

        var before = MapToDto(entity);
        entity.CameraRequired = request.CameraRequired;
        entity.CameraUnavailablePolicy = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.CameraUnavailablePolicy);
        Touch(entity);
        AddAuditEntry(actor, entity.Subject.UniversityId, "UpdateCameraPolicy", "ExamSubject", id, before, MapToDto(entity));
        await SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return MapToDto(entity);
    }
}
