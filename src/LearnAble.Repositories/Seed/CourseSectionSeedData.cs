using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Seed;

public static class CourseSectionSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly (string SubjectCode, short Capacity, CourseSectionStatus Status)[] Data =
    {
        ("PRO192", 40, CourseSectionStatus.Closed),
        ("DBI202", 35, CourseSectionStatus.Closed),
        ("AIM301", 30, CourseSectionStatus.Closed),
        ("IBP301", 40, CourseSectionStatus.Closed),
        ("GRA301", 25, CourseSectionStatus.Closed),
        ("MMC101", 25, CourseSectionStatus.Closed),
        ("CSD201", 30, CourseSectionStatus.Closed),
        ("NWC203", 30, CourseSectionStatus.Closed),
        ("MGM101", 45, CourseSectionStatus.Open),
        ("MKT101", 40, CourseSectionStatus.Open),
        ("ENG302", 35, CourseSectionStatus.Open),
        ("PRF192", 45, CourseSectionStatus.Closed),
        ("PRF101", 45, CourseSectionStatus.Closed),
        ("MAD101", 40, CourseSectionStatus.Closed),
        ("CEA201", 35, CourseSectionStatus.Closed),
        ("OSG202", 35, CourseSectionStatus.Closed),
        ("SWE201c", 40, CourseSectionStatus.Closed),
        ("SWR302", 35, CourseSectionStatus.Closed),
        ("PRN211", 35, CourseSectionStatus.Open),
        ("PRN221", 35, CourseSectionStatus.Open),
        ("PRN231", 35, CourseSectionStatus.Open),
        ("PRJ301", 30, CourseSectionStatus.Open),
        ("PRJ311", 30, CourseSectionStatus.Open),
        ("ITE302c", 45, CourseSectionStatus.Open),
        ("SWE301", 35, CourseSectionStatus.Open),
        ("AAL301", 30, CourseSectionStatus.Open),
        ("AIW301", 30, CourseSectionStatus.Open),
        ("NWC204", 30, CourseSectionStatus.Open),
        ("SWP391", 25, CourseSectionStatus.Open),
        ("SWP490", 25, CourseSectionStatus.Open),
    };

    public static List<CourseSection> GetSeedCourseSections()
    {
        var result = new List<CourseSection>();
        for (var i = 0; i < Data.Length; i++)
        {
            var (subjectCode, capacity, status) = Data[i];
            result.Add(new CourseSection
            {
                SectionId = SeedIds.CourseSections[i],
                SubjectId = SeedIds.Subjects[i],
                SemesterId = SeedIds.Semesters[i % SeedIds.Semesters.Length],
                LecturerId = SeedIds.LecturerUsers[i % SeedIds.LecturerUsers.Length],
                LecturerRole = UserRole.Lecturer,
                SectionCode = $"{subjectCode}-01",
                Capacity = capacity,
                Status = status,
                CreatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
