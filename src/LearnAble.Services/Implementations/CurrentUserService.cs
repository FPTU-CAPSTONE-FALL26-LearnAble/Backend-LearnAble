using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed class CurrentUserService(ICurrentUserRepository repository, IUniversityAccessContext actor,
    IUserPhotoStorage photos, TimeProvider time) : ICurrentUserService
{
    public async Task<CurrentUserDto?> GetAsync(CancellationToken ct)
    {
        if (!actor.UserId.HasValue) { return null; }
        var data = await repository.GetAsync(actor.UserId.Value, ct);
        var user = data?.User;
        if (user is null || user.Status != UserStatus.Active || user.UniversityId != actor.UniversityId ||
            user.Role.ToString() != actor.Role || user.SecurityVersion != actor.SecurityVersion)
        { return null; }

        UserPhotoDto? photo = null;
        if ((user.Role is UserRole.Student or UserRole.Staff or UserRole.Lecturer or UserRole.Examiner) && user.Photo is { } current &&
            current.Upload.UniversityId == user.UniversityId && current.Upload.Status == "Attached")
        {
            var expires = time.GetUtcNow().AddMinutes(5);
            photo = new(await photos.GetReadUrlAsync(current.Upload.Bucket, current.Upload.ObjectKey, expires, ct), expires, current.Revision, current.FaceCheck);
        }
        var university = user.University;
        return new(user.UserId, user.UniversityId, user.UserCode, user.FullName, user.Email, user.Role.ToString(),
            user.MustChangePassword, user.Status.ToString(), user.Phone, user.DateOfBirth, user.Gender,
            university is null ? null : new(university.UniversityId, university.Code, university.Name, university.ShortName, university.LogoUrl), photo, data!.GoogleLinked);
    }
}
