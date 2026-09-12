using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Seed;

public static class CurriculumSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly (string Code, string Name, int IntakeYear, CurriculumStatus Status, bool Approved)[] Data =
    {
        ("SE-K17", "Software Engineering Curriculum K17", 2021, CurriculumStatus.Active, true),
        ("IT-K17", "Information Assurance Curriculum K17", 2021, CurriculumStatus.Active, true),
        ("AI-K18", "Artificial Intelligence Curriculum K18", 2022, CurriculumStatus.Active, true),
        ("IB-K18", "International Business Administration Curriculum K18", 2022, CurriculumStatus.Active, true),
        ("GD-K19", "Graphic Design Curriculum K19", 2023, CurriculumStatus.Draft, false),
        ("MC-K19", "Digital Media Production Curriculum K19", 2023, CurriculumStatus.Active, true),
        ("DS-K19", "Data Science Curriculum K19", 2023, CurriculumStatus.Active, true),
        ("CS-K20", "Cyber Security Curriculum K20", 2024, CurriculumStatus.Draft, false),
        ("BA-K16", "Business Administration Curriculum K16", 2020, CurriculumStatus.Archived, true),
        ("DM-K20", "Digital Marketing Curriculum K20", 2024, CurriculumStatus.Active, true),
        ("LA-K16", "English Studies Curriculum K16", 2020, CurriculumStatus.Archived, true),
    };

    public static List<Curriculum> GetSeedCurriculums()
    {
        var result = new List<Curriculum>();
        for (var i = 0; i < Data.Length; i++)
        {
            var (code, name, intakeYear, status, approved) = Data[i];
            var effectiveFrom = new DateOnly(intakeYear, 9, 1);
            var isArchived = status == CurriculumStatus.Archived;

            result.Add(new Curriculum
            {
                CurriculumId = SeedIds.Curriculums[i],
                MajorId = SeedIds.Majors[i],
                CurriculumCode = code,
                CurriculumName = name,
                Version = "1.0",
                IntakeYear = (short)intakeYear,
                EffectiveFrom = effectiveFrom,
                EffectiveTo = isArchived ? effectiveFrom.AddYears(4) : null,
                TotalCredits = 145,
                Status = status,
                ApprovedBy = approved ? SeedIds.AdminUser : null,
                ApprovedAt = approved ? SeedCreatedAt : null,
                CreatedAt = SeedCreatedAt,
                UpdatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
