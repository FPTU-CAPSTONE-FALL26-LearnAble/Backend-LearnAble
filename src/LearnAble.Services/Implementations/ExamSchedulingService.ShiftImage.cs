using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamSchedulingService
{
    public async Task<AttemptPlaybackDto> GetMyShiftImageAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        if (_access?.Role != "Student" || _access.UserId is not Guid studentId || _access.UniversityId is not Guid universityId)
        { throw new ExamSchedulingException(ExamSchedulingError.NotFound, "Shift image not found."); }
        var image = await _repository.GetStudentShiftImageAsync(scheduleId, studentId, universityId, cancellationToken)
            ?? throw new ExamSchedulingException(ExamSchedulingError.NotFound, "Shift image not found.");
        var storage = _shiftImageStorage ?? throw new FileStorageException();
        if (!await storage.ExistsAsync(image.Bucket, image.ObjectKey, cancellationToken))
        { throw new ExamSchedulingException(ExamSchedulingError.NotFound, "Shift image not found."); }
        var expiresAt = _time.GetUtcNow().AddMinutes(10);
        return new(await storage.GetReadUrlAsync(image.Bucket, image.ObjectKey, expiresAt, cancellationToken), expiresAt);
    }
}
