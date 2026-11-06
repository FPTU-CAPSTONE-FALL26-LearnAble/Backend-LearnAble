using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresExamStudentImportTests
{
    [PostgresExamFact]
    public async Task Scoped_Batched_Code_Lookup_And_Validated_List_Work_With_Real_Postgres()
    {
        using var factory = new AudioApiFactory(PostgresNotificationTests.Options());
        using var api = new ExamStudentImportApiTests(factory);
        // Cross the 1000-code repository query boundary using a single workbook.
        await api.Validate_Large_List(1200);
        await api.Template_Validate_And_Use_Resolved_List_In_Bulk_Without_Import_Writes();
        await api.Foreign_School_Codes_Do_Not_Resolve_And_Foreign_Exam_Is_Hidden();
        await api.Case_Insensitive_Ambiguity_Is_Rejected_Instead_Of_Selecting_An_Arbitrary_Account();
    }
}
