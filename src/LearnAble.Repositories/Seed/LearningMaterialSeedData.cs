using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Seed;

public static class LearningMaterialSeedData
{
    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly (string SubjectCode, string SubjectName, MaterialType Type, MaterialStatus Status, OcrStatus Ocr)[] Data =
    {
        ("PRO192", "Object-Oriented Programming", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("DBI202", "Introduction to Databases", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("AIM301", "Artificial Intelligence and Machine Learning", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("IBP301", "International Business", MaterialType.DOCX, MaterialStatus.Published, OcrStatus.Done),
        ("GRA301", "Graphic Design", MaterialType.IMAGE, MaterialStatus.Draft, OcrStatus.NotRequired),
        ("MMC101", "Introduction to Multimedia Communication", MaterialType.AUDIO, MaterialStatus.Draft, OcrStatus.NotRequired),
        ("CSD201", "Data Structures and Algorithms", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("NWC203", "Computer Networks", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Processing),
        ("MGM101", "Management Principles", MaterialType.DOCX, MaterialStatus.Published, OcrStatus.Done),
        ("MKT101", "Marketing Principles", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Pending),
        ("ENG302", "Advanced Academic English", MaterialType.TEXT, MaterialStatus.Published, OcrStatus.NotRequired),
        ("PRF192", "Programming Fundamentals", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("PRF101", "Programming Fundamentals", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("MAD101", "Discrete Mathematics", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("CEA201", "Computer Organization and Architecture", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("OSG202", "Operating Systems", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("SWE201c", "Introduction to Software Engineering", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("SWR302", "Software Testing", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Processing),
        ("PRN211", "Basic Cross-Platform Application Programming with .NET", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("PRN221", ".NET Web API Development", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("PRN231", ".NET Web Development", MaterialType.PDF, MaterialStatus.Draft, OcrStatus.Pending),
        ("PRJ301", "Java Web Application Development", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("PRJ311", "Java Desktop Application Development", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("ITE302c", "IT Ethics", MaterialType.DOCX, MaterialStatus.Published, OcrStatus.Done),
        ("SWE301", "Software Requirement", MaterialType.DOCX, MaterialStatus.Published, OcrStatus.Done),
        ("AAL301", "Advanced Algorithms", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("AIW301", "Applied Artificial Intelligence", MaterialType.PDF, MaterialStatus.Published, OcrStatus.Done),
        ("NWC204", "Advanced Computer Networks", MaterialType.PDF, MaterialStatus.Draft, OcrStatus.Processing),
        ("SWP391", "Software Development Project", MaterialType.DOCX, MaterialStatus.Draft, OcrStatus.NotRequired),
        ("SWP490", "Graduation Thesis", MaterialType.PDF, MaterialStatus.Draft, OcrStatus.NotRequired),
    };

    public static List<LearningMaterial> GetSeedLearningMaterials()
    {
        var result = new List<LearningMaterial>();
        for (var i = 0; i < Data.Length; i++)
        {
            var (subjectCode, subjectName, type, status, ocr) = Data[i];
            var extension = type switch
            {
                MaterialType.PDF => "pdf",
                MaterialType.DOCX => "docx",
                MaterialType.IMAGE => "png",
                MaterialType.AUDIO => "mp3",
                _ => "txt"
            };
            var mimeType = type switch
            {
                MaterialType.PDF => "application/pdf",
                MaterialType.DOCX => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                MaterialType.IMAGE => "image/png",
                MaterialType.AUDIO => "audio/mpeg",
                _ => "text/plain"
            };
            var fileName = $"{subjectCode.ToLowerInvariant()}-material.{extension}";

            result.Add(new LearningMaterial
            {
                MaterialId = SeedIds.LearningMaterials[i],
                UniversityId = SeedIds.Universities[0],
                Revision = SeedIds.LearningMaterials[i],
                TopicId = SeedIds.Topics[i],
                UploadedBy = SeedIds.LecturerUsers[i % SeedIds.LecturerUsers.Length],
                UploaderRole = UserRole.Lecturer,
                Title = $"{subjectName} - Lecture Material",
                Description = $"Primary learning material for {subjectName}",
                MaterialType = type,
                FileUrl = $"https://cdn.learnable.edu.vn/materials/{fileName}",
                FileName = fileName,
                MimeType = mimeType,
                FileSizeBytes = 2_048_000,
                PageCount = type == MaterialType.PDF ? 40 : null,
                OcrStatus = ocr,
                OcrText = ocr == OcrStatus.Done ? $"Extracted text for {subjectName}." : null,
                IsTtsReady = ocr == OcrStatus.Done,
                IndexingStatus = status == MaterialStatus.Published ? IndexingStatus.Completed : IndexingStatus.Pending,
                Status = status,
                UploadedAt = SeedCreatedAt,
                UpdatedAt = SeedCreatedAt
            });
        }

        return result;
    }
}
