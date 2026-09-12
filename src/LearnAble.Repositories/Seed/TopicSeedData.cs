using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Seed;

public static class TopicSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly string[] SubjectNames =
    {
        "Object-Oriented Programming",
        "Introduction to Databases",
        "Artificial Intelligence and Machine Learning",
        "International Business",
        "Graphic Design",
        "Introduction to Multimedia Communication",
        "Data Structures and Algorithms",
        "Computer Networks",
        "Management Principles",
        "Marketing Principles",
        "Advanced Academic English",
        "Programming Fundamentals",
        "Programming Fundamentals",
        "Discrete Mathematics",
        "Computer Organization and Architecture",
        "Operating Systems",
        "Introduction to Software Engineering",
        "Software Testing",
        "Basic Cross-Platform Application Programming with .NET",
        ".NET Web API Development",
        ".NET Web Development",
        "Java Web Application Development",
        "Java Desktop Application Development",
        "IT Ethics",
        "Software Requirement",
        "Advanced Algorithms",
        "Applied Artificial Intelligence",
        "Advanced Computer Networks",
        "Software Development Project",
        "Graduation Thesis",
    };

    public static List<Topic> GetSeedTopics()
    {
        var result = new List<Topic>();
        for (var i = 0; i < SubjectNames.Length; i++)
        {
            result.Add(new Topic
            {
                TopicId = SeedIds.Topics[i],
                SubjectId = SeedIds.Subjects[i],
                SyllabusId = SeedIds.Syllabi[i],
                TopicCode = "T1",
                TopicName = $"Introduction to {SubjectNames[i]}",
                Description = $"Overview topic for {SubjectNames[i]}",
                DisplayOrder = 1,
                IsActive = true,
                CreatedAt = SeedCreatedAt,
                UpdatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
