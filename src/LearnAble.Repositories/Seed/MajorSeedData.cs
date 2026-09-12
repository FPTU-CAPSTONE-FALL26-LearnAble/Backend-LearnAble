using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Seed;

public static class MajorSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly (string Code, string Name)[] Data =
    {
        ("SE_SE", "Software Engineering"),
        ("IT_IA", "Information Assurance"),
        ("AI_AI", "Artificial Intelligence"),
        ("IB_IBA", "International Business Administration"),
        ("GD_GD", "Graphic Design"),
        ("MC_DMP", "Digital Media Production"),
        ("DS_DS", "Data Science"),
        ("CS_CSEC", "Cyber Security"),
        ("BA_BA", "Business Administration"),
        ("DM_DM", "Digital Marketing"),
        ("LA_ENG", "English Studies"),
    };

    public static List<Major> GetSeedMajors()
    {
        var result = new List<Major>();
        for (var i = 0; i < Data.Length; i++)
        {
            result.Add(new Major
            {
                MajorId = SeedIds.Majors[i],
                DepartmentId = SeedIds.Departments[i],
                MajorCode = Data[i].Code,
                MajorName = Data[i].Name,
                Description = $"{Data[i].Name} major",
                IsActive = true,
                CreatedAt = SeedCreatedAt,
                UpdatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
