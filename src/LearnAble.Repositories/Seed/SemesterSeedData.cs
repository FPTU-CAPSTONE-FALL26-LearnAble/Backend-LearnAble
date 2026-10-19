using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Seed;

public static class SemesterSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly (string Code, string Name, string AcademicYear, DateOnly Start, DateOnly End, SemesterStatus Status)[] Data =
    {
        ("SP24", "Spring 2024", "2023-2024", new DateOnly(2024, 1, 8), new DateOnly(2024, 5, 3), SemesterStatus.Closed),
        ("SU24", "Summer 2024", "2023-2024", new DateOnly(2024, 5, 13), new DateOnly(2024, 8, 30), SemesterStatus.Closed),
        ("FA24", "Fall 2024", "2024-2025", new DateOnly(2024, 9, 9), new DateOnly(2024, 12, 27), SemesterStatus.Closed),
        ("SP25", "Spring 2025", "2024-2025", new DateOnly(2025, 1, 6), new DateOnly(2025, 5, 2), SemesterStatus.Closed),
        ("SU25", "Summer 2025", "2024-2025", new DateOnly(2025, 5, 12), new DateOnly(2025, 8, 29), SemesterStatus.Closed),
        ("FA25", "Fall 2025", "2025-2026", new DateOnly(2025, 9, 8), new DateOnly(2025, 12, 26), SemesterStatus.Closed),
        ("SP26", "Spring 2026", "2025-2026", new DateOnly(2026, 1, 5), new DateOnly(2026, 5, 1), SemesterStatus.Closed),
        ("SU26", "Summer 2026", "2025-2026", new DateOnly(2026, 5, 11), new DateOnly(2026, 8, 28), SemesterStatus.Closed),
        ("FA26", "Fall 2026", "2026-2027", new DateOnly(2026, 9, 7), new DateOnly(2026, 12, 25), SemesterStatus.Ongoing),
        ("SP27", "Spring 2027", "2026-2027", new DateOnly(2027, 1, 4), new DateOnly(2027, 5, 1), SemesterStatus.Planned),
        ("SU27", "Summer 2027", "2026-2027", new DateOnly(2027, 5, 10), new DateOnly(2027, 8, 27), SemesterStatus.Planned),
    };

    public static List<Semester> GetSeedSemesters()
    {
        var result = new List<Semester>();
        for (var i = 0; i < Data.Length; i++)
        {
            var (code, name, academicYear, start, end, status) = Data[i];
            result.Add(new Semester
            {
                SemesterId = SeedIds.Semesters[i],
                UniversityId = SeedIds.Universities[0],
                SemesterCode = code,
                SemesterName = name,
                AcademicYear = academicYear,
                StartDate = start,
                EndDate = end,
                Status = status,
                CreatedAt = SeedCreatedAt,
                UpdatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
