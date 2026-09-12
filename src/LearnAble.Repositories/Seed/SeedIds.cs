namespace LearnAble.BE.Repositories.Seed;

internal static class SeedIds
{
    public static readonly Guid[] LecturerUsers = CreateRange("22222222", 11);
    public static readonly Guid[] StudentUsers = CreateRange("33333333", 11);

    public static readonly Guid[] Departments = CreateRange("44444444", 11);
    public static readonly Guid[] Majors = CreateRange("55555555", 11);
    public static readonly Guid[] Specializations = CreateRange("66666666", 11);
    public static readonly Guid[] Curriculums = CreateRange("77777777", 11);
    public static readonly Guid[] LecturerProfiles = CreateRange("88888888", 11);
    public static readonly Guid[] StudentProfiles = CreateRange("99999999", 11);
    public static readonly Guid[] Subjects = CreateRange("aaaaaaaa", 64);
    public static readonly Guid[] Syllabi = CreateRange("bbbbbbbb", 30);
    public static readonly Guid[] Topics = CreateRange("cccccccc", 30);
    public static readonly Guid[] Semesters = CreateRange("dddddddd", 11);
    public static readonly Guid[] CourseSections = CreateRange("eeeeeeee", 30);
    public static readonly Guid[] LearningMaterials = CreateRange("ffffffff", 30);
    public static readonly Guid[] Questions = CreateRange("12121212", 30);
    public static readonly Guid[] QuestionOptions = CreateRange("34343434", 30);

    public static readonly Guid AdminUser = Guid.Parse("11111111-0000-0000-0000-000000000001");

    private static Guid[] CreateRange(string prefix, int count)
    {
        var result = new Guid[count];
        for (var i = 1; i <= count; i++)
        {
            result[i - 1] = Guid.Parse($"{prefix}-0000-0000-0000-{i:D12}");
        }

        return result;
    }
}
