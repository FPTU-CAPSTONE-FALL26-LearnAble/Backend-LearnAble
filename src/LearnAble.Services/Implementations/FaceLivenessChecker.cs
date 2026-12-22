using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

// A real presentation-attack detector must replace this implementation before production use.
public sealed class FaceLivenessChecker : IFaceLivenessChecker
{
    public bool Available => false;
    public Task<FaceLivenessResult> CheckAsync(IReadOnlyList<byte[]> frames, CancellationToken ct) =>
        Task.FromResult(FaceLivenessResult.NotChecked);
}
