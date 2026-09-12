using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Seed;

public static class SpecializationSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly (string Code, string Name)[] Data =
    {
        ("SE_WEB", "Web Application Development"),
        ("IT_NET", "Network Security"),
        ("AI_ML", "Machine Learning Engineering"),
        ("IB_GTM", "Global Trade Management"),
        ("GD_BID", "Brand Identity Design"),
        ("MC_VID", "Video Production"),
        ("DS_BDA", "Big Data Analytics"),
        ("CS_PEN", "Penetration Testing"),
        ("BA_HRM", "Human Resource Management"),
        ("DM_SMM", "Social Media Marketing"),
        ("LA_TRI", "Translation & Interpretation"),
    };

    public static List<Specialization> GetSeedSpecializations()
    {
        var result = new List<Specialization>();
        for (var i = 0; i < Data.Length; i++)
        {
            result.Add(new Specialization
            {
                SpecializationId = SeedIds.Specializations[i],
                MajorId = SeedIds.Majors[i],
                SpecializationCode = Data[i].Code,
                SpecializationName = Data[i].Name,
                Description = $"{Data[i].Name} track",
                IsActive = true,
                CreatedAt = SeedCreatedAt,
                UpdatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
