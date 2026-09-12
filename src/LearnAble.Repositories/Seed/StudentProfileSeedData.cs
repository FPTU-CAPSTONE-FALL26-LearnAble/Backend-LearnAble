using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Seed;

public static class StudentProfileSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly (int IntakeYear, short CurrentSemester, EnrollmentStatus Status)[] Data =
    {
        (2021, 8, EnrollmentStatus.Studying),
        (2021, 8, EnrollmentStatus.Studying),
        (2022, 6, EnrollmentStatus.Studying),
        (2022, 6, EnrollmentStatus.Studying),
        (2023, 4, EnrollmentStatus.Reserved),
        (2023, 4, EnrollmentStatus.Studying),
        (2023, 4, EnrollmentStatus.Studying),
        (2024, 2, EnrollmentStatus.Studying),
        (2020, 9, EnrollmentStatus.Graduated),
        (2024, 2, EnrollmentStatus.Studying),
        (2020, 9, EnrollmentStatus.Graduated),
    };

    public static List<StudentProfile> GetSeedStudentProfiles()
    {
        var result = new List<StudentProfile>();
        for (var i = 0; i < Data.Length; i++)
        {
            var (intakeYear, currentSemester, status) = Data[i];
            result.Add(new StudentProfile
            {
                StudentProfileId = SeedIds.StudentProfiles[i],
                UserId = SeedIds.StudentUsers[i],
                UserRole = UserRole.Student,
                MajorId = SeedIds.Majors[i],
                SpecializationId = SeedIds.Specializations[i],
                CurriculumId = SeedIds.Curriculums[i],
                IntakeYear = (short)intakeYear,
                CurrentSemester = currentSemester,
                EnrollmentStatus = status,
                CreatedAt = SeedCreatedAt,
                UpdatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
