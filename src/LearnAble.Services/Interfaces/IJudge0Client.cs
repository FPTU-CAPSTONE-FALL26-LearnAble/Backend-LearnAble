using LearnAble.BE.Services.Coding;

namespace LearnAble.BE.Services.Interfaces;

public interface IJudge0Client
{
    Task<IReadOnlyList<Judge0Language>> GetLanguagesAsync(CancellationToken cancellationToken);
    Task<string> DispatchAsync(Judge0Execution execution, CancellationToken cancellationToken);
    Task<Judge0Status> GetStatusAsync(string submissionToken, CancellationToken cancellationToken);
    Task<Judge0Output> GetOutputAsync(string submissionToken, CancellationToken cancellationToken);
}
