using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Seed;

public static class QuestionSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly (string Content, QuestionType Type, QuestionDifficulty Difficulty)[] Data =
    {
        ("Which OOP principle allows a subclass to provide a specific implementation of a method already defined in its superclass?", QuestionType.Single, QuestionDifficulty.Medium),
        ("Which SQL clause is used to filter the rows returned by a query?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which of the following are supervised learning algorithms?", QuestionType.Multiple, QuestionDifficulty.Medium),
        ("Which document governs tariffs between WTO member states?", QuestionType.Single, QuestionDifficulty.Hard),
        ("Which principle relates to visual hierarchy in a design layout?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which transition type is most common in narrative video editing?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which data structure retrieves elements in Last-In-First-Out (LIFO) order?", QuestionType.Single, QuestionDifficulty.Medium),
        ("Which of the following are valid network topologies?", QuestionType.Multiple, QuestionDifficulty.Medium),
        ("Which management function involves setting organizational goals?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which metric measures the return on a digital marketing campaign?", QuestionType.Single, QuestionDifficulty.Medium),
        ("Which technique improves fluency in spoken business English?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which control structure repeats a block of code while a condition remains true?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which data type stores a single character in C?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which structure represents a set of objects with directed connections between pairs?", QuestionType.Single, QuestionDifficulty.Medium),
        ("Which unit of the CPU performs arithmetic and logical operations?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which scheduling algorithm assigns the CPU to the process with the shortest expected run time?", QuestionType.Single, QuestionDifficulty.Medium),
        ("Which software development model progresses linearly through distinct phases without revisiting earlier ones?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which testing technique verifies code without executing the program?", QuestionType.Single, QuestionDifficulty.Medium),
        ("Which .NET runtime enables building applications that run on Windows, macOS, and Linux?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which HTTP method is idempotent and used to update an existing resource entirely?", QuestionType.Single, QuestionDifficulty.Medium),
        ("Which ASP.NET Core pattern separates an application into Model, View, and Controller components?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which Java technology is used to generate dynamic web pages on the server side?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which Java library provides components for building desktop graphical user interfaces?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which principle requires IT professionals to protect user data from unauthorized access?", QuestionType.Single, QuestionDifficulty.Easy),
        ("Which document formally captures what a system must do from the user's perspective?", QuestionType.Single, QuestionDifficulty.Medium),
        ("What is the time complexity of binary search on a sorted array of n elements?", QuestionType.Single, QuestionDifficulty.Medium),
        ("Which AI technique enables a system to improve performance through experience without explicit reprogramming?", QuestionType.Single, QuestionDifficulty.Medium),
        ("Which technology allows multiple virtual networks to run isolated on the same physical network?", QuestionType.Single, QuestionDifficulty.Hard),
        ("Which project artifact tracks and prioritizes remaining work items in Agile development?", QuestionType.Single, QuestionDifficulty.Medium),
        ("Which section of a thesis summarizes the research problem, methodology, and key findings?", QuestionType.Single, QuestionDifficulty.Easy),
    };

    public static List<Question> GetSeedQuestions()
    {
        var result = new List<Question>();
        for (var i = 0; i < Data.Length; i++)
        {
            var (content, type, difficulty) = Data[i];
            result.Add(new Question
            {
                ExamTypeId = i % 2 == 0 ? ExamTypeSeedData.DevelopmentMidtermId : ExamTypeSeedData.DevelopmentFinalId,
                QuestionId = SeedIds.Questions[i],
                TopicId = SeedIds.Topics[i],
                CreatedBy = SeedIds.LecturerUsers[i % SeedIds.LecturerUsers.Length],
                CreatorRole = UserRole.Lecturer,
                Content = content,
                QuestionType = type,
                Difficulty = difficulty,
                AudioHintText = null,
                DefaultScore = 1.00m,
                SourceType = QuestionSourceType.Manual,
                Status = QuestionStatus.Active,
                CreatedAt = SeedCreatedAt,
                UpdatedAt = SeedCreatedAt
            });
        }

        return result;
    }

    public static List<QuestionOption> GetSeedQuestionOptions()
    {
        // 3 options each for the first 10 questions (30 rows total); the remaining 20 questions have no seeded options.
        var data = new (int QuestionIndex, string Content, bool IsCorrect)[]
        {
            (0, "Method Overriding", true),
            (0, "Method Overloading", false),
            (0, "Encapsulation", false),

            (1, "WHERE", true),
            (1, "ORDER BY", false),
            (1, "GROUP BY", false),

            (2, "Linear Regression", true),
            (2, "Decision Tree Classification", true),
            (2, "K-Means Clustering", false),

            (3, "General Agreement on Tariffs and Trade (GATT)", true),
            (3, "Kyoto Protocol", false),
            (3, "World Health Organization (WHO) Charter", false),

            (4, "Contrast", true),
            (4, "File compression", false),
            (4, "Network latency", false),

            (5, "Straight Cut", true),
            (5, "Wipe", false),
            (5, "Iris", false),

            (6, "Stack", true),
            (6, "Queue", false),
            (6, "Linked List", false),

            (7, "Star Topology", true),
            (7, "Bus Topology", true),
            (7, "Encryption Algorithm", false),

            (8, "Planning", true),
            (8, "Controlling", false),
            (8, "Staffing", false),

            (9, "Return on Investment (ROI)", true),
            (9, "Bounce Rate", false),
            (9, "Page Load Time", false),
        };

        var result = new List<QuestionOption>();
        var displayOrderByQuestion = new Dictionary<int, short>();

        for (var i = 0; i < data.Length; i++)
        {
            var (questionIndex, content, isCorrect) = data[i];
            var order = displayOrderByQuestion.GetValueOrDefault(questionIndex, (short)0);
            order++;
            displayOrderByQuestion[questionIndex] = order;

            result.Add(new QuestionOption
            {
                OptionId = SeedIds.QuestionOptions[i],
                QuestionId = SeedIds.Questions[questionIndex],
                Content = content,
                IsCorrect = isCorrect,
                DisplayOrder = order,
                CreatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
