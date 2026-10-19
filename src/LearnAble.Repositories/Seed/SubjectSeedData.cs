using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Seed;

public static class SubjectSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    // DepartmentIndex refers to SeedIds.Departments (SE=0, IT=1, AI=2, IB=3, GD=4, MC=5, DS=6, CS=7, BA=8, DM=9, LA=10).
    // Null = university-wide course with no single owning department (general education, soft skills, PE, ideology, OJT).
    private static readonly (string Code, string NameEn, int? DepartmentIndex)[] Data =
    {
        // --- The original 11 (index/department alignment must not change: Topic/LearningMaterial/CourseSection/Question key off these by position) ---
        ("PRO192", "Object-Oriented Programming", 0),
        ("DBI202", "Introduction to Databases", 1),
        ("AIM301", "Artificial Intelligence and Machine Learning", 2),
        ("IBP301", "International Business", 3),
        ("GRA301", "Graphic Design", 4),
        ("MMC101", "Introduction to Multimedia Communication", 5),
        ("CSD201", "Data Structures and Algorithms", 6),
        ("NWC203", "Computer Networks", 7),
        ("MGM101", "Management Principles", 8),
        ("MKT101", "Marketing Principles", 9),
        ("ENG302", "Advanced Academic English", 10),

        // --- IT & Software (SE=0 / IT=1 / AI=2 / DS=6 / CS=7) ---
        ("PRF192", "Programming Fundamentals", 0),
        ("PRF101", "Programming Fundamentals", 0),
        ("MAD101", "Discrete Mathematics", 0),
        ("CEA201", "Computer Organization and Architecture", 1),
        ("OSG202", "Operating Systems", 1),
        ("SWE201c", "Introduction to Software Engineering", 0),
        ("SWR302", "Software Testing", 0),
        ("PRN211", "Basic Cross-Platform Application Programming with .NET", 0),
        ("PRN221", ".NET Web API Development", 0),
        ("PRN231", ".NET Web Development", 0),
        ("PRJ301", "Java Web Application Development", 0),
        ("PRJ311", "Java Desktop Application Development", 0),
        ("ITE302c", "IT Ethics", 1),
        ("SWE301", "Software Requirement", 0),
        ("AAL301", "Advanced Algorithms", 6),
        ("AIW301", "Applied Artificial Intelligence", 2),
        ("NWC204", "Advanced Computer Networks", 7),
        ("SWP391", "Software Development Project", 0),
        ("SWP490", "Graduation Thesis", 0),

        // --- Economics & Business Administration (BA=8) ---
        ("ECO111", "Microeconomics", 8),
        ("ECO121", "Macroeconomics", 8),
        ("ACC101", "Financial Accounting", 8),
        ("FIN202", "Corporate Finance", 8),
        ("SSM301", "Strategic Management", 8),
        ("OBR301", "Organizational Behavior", 8),
        ("ENT301", "Entrepreneurship", 8),

        // --- Language & Multimedia Communication (LA=10 / GD=4) ---
        ("ENG111", "Elementary English", 10),
        ("JAP111", "Elementary Japanese", 10),
        ("JAP321", "Upper-Intermediate Japanese", 10),
        ("CHN111", "Elementary Chinese", 10),
        ("CHN211", "Intermediate Chinese", 10),
        ("KOR111", "Elementary Korean", 10),
        ("GRA401", "Advanced Graphic Design", 4),

        // --- General education, soft skills & traditional instruments (university-wide, no owning department) ---
        ("CSI104", "Introduction to Computer Science", null),
        ("CSI105", "Introduction to Computer Science", null),
        ("MAC101", "Calculus", null),
        ("SSG104", "Soft Skills", null),
        ("SSG101", "Soft Skills", null),
        ("VOV114", "Vovinam 1", null),
        ("VOV124", "Vovinam 2", null),
        ("VOV134", "Vovinam 3", null),
        ("GDQ101", "National Defense Education 1", null),
        ("GDQ102", "National Defense Education 2", null),
        ("GDQ103", "National Defense Education 3", null),
        ("GDQ104", "National Defense Education 4", null),
        ("SST101", "Traditional Musical Instruments 1", null),
        ("SST102", "Traditional Musical Instruments 2", null),
        ("HOC101", "Ho Chi Minh Thought", null),
        ("HCM201", "History of the Communist Party of Vietnam", null),
        ("MLN111", "Marxist-Leninist Philosophy", null),
        ("MLN121", "Political Economy of Marxism-Leninism", null),

        // --- On-the-Job Training ---
        ("OJT401", "On-the-Job Training 1", null),
        ("OJT402", "On-the-Job Training 2", null),
    };

    public static List<Subject> GetSeedSubjects()
    {
        var result = new List<Subject>();
        for (var i = 0; i < Data.Length; i++)
        {
            var (code, nameEn, departmentIndex) = Data[i];
            result.Add(new Subject
            {
                SubjectId = SeedIds.Subjects[i],
                UniversityId = SeedIds.Universities[0],
                DepartmentId = departmentIndex.HasValue ? SeedIds.Departments[departmentIndex.Value] : null,
                SubjectCode = code,
                SubjectNameEn = nameEn,
                SubjectNameVi = null,
                Description = $"{nameEn} course",
                IsActive = true,
                CreatedAt = SeedCreatedAt,
                UpdatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
