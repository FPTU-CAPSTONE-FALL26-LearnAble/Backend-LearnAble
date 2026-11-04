using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Seed;

public static class StudentProfileSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly (int IntakeYear, EnrollmentStatus Status)[] Data =
    {
        (2021, EnrollmentStatus.Studying),
        (2021, EnrollmentStatus.Studying),
        (2022, EnrollmentStatus.Studying),
        (2022, EnrollmentStatus.Studying),
        (2023, EnrollmentStatus.Reserved),
        (2023, EnrollmentStatus.Studying),
        (2023, EnrollmentStatus.Studying),
        (2024, EnrollmentStatus.Studying),
        (2020, EnrollmentStatus.Graduated),
        (2024, EnrollmentStatus.Studying),
        (2020, EnrollmentStatus.Graduated),
    };

    public static List<StudentProfile> GetSeedStudentProfiles()
    {
        var result = new List<StudentProfile>();
        for (var i = 0; i < Data.Length; i++)
        {
            var (intakeYear, status) = Data[i];
            result.Add(new StudentProfile
            {
                UserId = SeedIds.StudentUsers[i],
                UserRole = UserRole.Student,
                MajorId = SeedIds.Majors[i],
                CurriculumId = SeedIds.Curriculums[i],
                IntakeYear = (short)intakeYear,
                EnrollmentStatus = status,
                CreatedAt = SeedCreatedAt,
                UpdatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
