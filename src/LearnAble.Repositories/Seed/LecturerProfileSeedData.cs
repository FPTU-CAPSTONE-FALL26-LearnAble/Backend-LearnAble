using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Seed;

public static class LecturerProfileSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly (string Rank, string Office, int HireYear)[] Data =
    {
        ("Senior Lecturer", "A-101", 2014),
        ("Lecturer", "A-102", 2018),
        ("Assistant Professor", "A-201", 2016),
        ("Associate Professor", "A-202", 2011),
        ("Lecturer", "B-101", 2020),
        ("Senior Lecturer", "B-102", 2013),
        ("Lecturer", "B-201", 2019),
        ("Assistant Professor", "B-202", 2017),
        ("Associate Professor", "C-101", 2009),
        ("Lecturer", "C-102", 2021),
        ("Senior Lecturer", "C-201", 2015),
    };

    public static List<LecturerProfile> GetSeedLecturerProfiles()
    {
        var result = new List<LecturerProfile>();
        for (var i = 0; i < Data.Length; i++)
        {
            var (rank, office, hireYear) = Data[i];
            result.Add(new LecturerProfile
            {
                LecturerProfileId = SeedIds.LecturerProfiles[i],
                UserId = SeedIds.LecturerUsers[i],
                UserRole = UserRole.Lecturer,
                DepartmentId = SeedIds.Departments[i],
                AcademicRank = rank,
                OfficeRoom = office,
                HireDate = new DateOnly(hireYear, 8, 1),
                Bio = $"Lecturer profile for {rank.ToLowerInvariant()}.",
                CreatedAt = SeedCreatedAt,
                UpdatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
