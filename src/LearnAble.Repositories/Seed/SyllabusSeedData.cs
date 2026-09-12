using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Seed;

public static class SyllabusSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly (string SubjectCode, string SubjectName)[] Data =
    {
        ("PRO192", "Object-Oriented Programming"),
        ("DBI202", "Introduction to Databases"),
        ("AIM301", "Artificial Intelligence and Machine Learning"),
        ("IBP301", "International Business"),
        ("GRA301", "Graphic Design"),
        ("MMC101", "Introduction to Multimedia Communication"),
        ("CSD201", "Data Structures and Algorithms"),
        ("NWC203", "Computer Networks"),
        ("MGM101", "Management Principles"),
        ("MKT101", "Marketing Principles"),
        ("ENG302", "Advanced Academic English"),
        ("PRF192", "Programming Fundamentals"),
        ("PRF101", "Programming Fundamentals"),
        ("MAD101", "Discrete Mathematics"),
        ("CEA201", "Computer Organization and Architecture"),
        ("OSG202", "Operating Systems"),
        ("SWE201c", "Introduction to Software Engineering"),
        ("SWR302", "Software Testing"),
        ("PRN211", "Basic Cross-Platform Application Programming with .NET"),
        ("PRN221", ".NET Web API Development"),
        ("PRN231", ".NET Web Development"),
        ("PRJ301", "Java Web Application Development"),
        ("PRJ311", "Java Desktop Application Development"),
        ("ITE302c", "IT Ethics"),
        ("SWE301", "Software Requirement"),
        ("AAL301", "Advanced Algorithms"),
        ("AIW301", "Applied Artificial Intelligence"),
        ("NWC204", "Advanced Computer Networks"),
        ("SWP391", "Software Development Project"),
        ("SWP490", "Graduation Thesis"),
    };

    public static List<Syllabus> GetSeedSyllabi()
    {
        var result = new List<Syllabus>();
        for (var i = 0; i < Data.Length; i++)
        {
            var (subjectCode, subjectName) = Data[i];
            result.Add(new Syllabus
            {
                SyllabusId = SeedIds.Syllabi[i],
                SubjectId = SeedIds.Subjects[i],
                CreatedBy = SeedIds.LecturerUsers[i % SeedIds.LecturerUsers.Length],
                AuthorRole = UserRole.Lecturer,
                SyllabusCode = $"{subjectCode}-SYL-V1",
                SyllabusName = $"{subjectName} Syllabus",
                Version = "1.0",
                IsActive = true,
                CreatedAt = SeedCreatedAt,
                UpdatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
