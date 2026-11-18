using System.Text.Json.Serialization;
using LearnAble.BE.Services.Coding;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CodingJobRequestModel(Guid OperationId, long ExpectedRevision);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CodingConfigurationRequestModel(string InputDescription, string OutputDescription, string Constraints,
    string? StarterCode, decimal CpuSeconds, decimal WallSeconds, int MemoryKb, List<CodingTestCaseRequestModel> TestCases, Dictionary<string, string>? StarterCodes = null)
{
    public CodingQuestionDefinition ToServiceDto() => new(InputDescription, OutputDescription, Constraints, StarterCode ?? string.Empty,
        CpuSeconds, WallSeconds, MemoryKb, TestCases.Select(test => new CodingTestCase(test.Input,
            test.ExpectedOutput, test.Weight, test.IsPublic)).ToList(), StarterCodes);
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CodingTestCaseRequestModel(string Input, string ExpectedOutput, int Weight, bool IsPublic);
