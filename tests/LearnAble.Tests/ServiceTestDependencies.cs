using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Tests;

internal sealed record QuestionAccess(bool CanViewAnswers = true) : IQuestionAccessContext;

internal static class ServiceTestDependencies
{
    public static IQuestionAudioService Audio(LearnAbleDbContext context) => new QuestionAudioService(
        new QuestionRepository(context), new QuestionOptionRepository(context),
        new GenericRepository<QuestionAudio>(context), new GenericRepository<QuestionOptionAudio>(context),
        new FakeAudioStorage(), Options.Create(new S3AudioSettings()), NullLogger<QuestionAudioService>.Instance);
}
