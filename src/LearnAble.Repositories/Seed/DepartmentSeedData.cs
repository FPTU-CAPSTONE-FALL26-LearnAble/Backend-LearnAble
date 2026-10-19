using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Seed;

public static class DepartmentSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly (string Code, string Name)[] Data =
    {
        ("SE", "Software Engineering"),
        ("IT", "Information Technology"),
        ("AI", "Artificial Intelligence"),
        ("IB", "International Business"),
        ("GD", "Graphic Design"),
        ("MC", "Multimedia Communications"),
        ("DS", "Data Science"),
        ("CS", "Cyber Security"),
        ("BA", "Business Administration"),
        ("DM", "Digital Marketing"),
        ("LA", "Liberal Arts & Languages"),
    };

    public static List<Department> GetSeedDepartments()
    {
        var result = new List<Department>();
        for (var i = 0; i < Data.Length; i++)
        {
            result.Add(new Department
            {
                DepartmentId = SeedIds.Departments[i],
                UniversityId = SeedIds.Universities[0],
                DepartmentCode = Data[i].Code,
                DepartmentName = Data[i].Name,
                Description = $"{Data[i].Name} department",
                IsActive = true,
                CreatedAt = SeedCreatedAt,
                UpdatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
