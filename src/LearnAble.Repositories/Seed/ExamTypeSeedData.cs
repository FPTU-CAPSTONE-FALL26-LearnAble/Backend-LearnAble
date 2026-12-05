using LearnAble.BE.Repositories.Entities;
namespace LearnAble.BE.Repositories.Seed;
public static class ExamTypeSeedData
{
    public static readonly Guid DevelopmentMidtermId = Guid.Parse("b5fe0000-0000-0000-0000-000000000001");
    public static readonly Guid DevelopmentFinalId = Guid.Parse("b5fe0000-0000-0000-0000-000000000002");
    public static ExamType[] GetExamTypes() => new[]
    {
        new ExamType { UniversityId = SeedIds.Universities[0], ExamTypeId = DevelopmentMidtermId, Code = "DEV_MIDTERM", Name = "Midterm (development)", IsActive = true },
        new ExamType { UniversityId = SeedIds.Universities[0], ExamTypeId = DevelopmentFinalId, Code = "DEV_FINAL", Name = "Final (development)", IsActive = true }
    };
}
