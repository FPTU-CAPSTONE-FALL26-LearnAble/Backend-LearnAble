namespace LearnAble.BE.Services.Interfaces;

public interface IQuestionActivationService
{
    Task ActivateQuestionAsync(Guid id, CancellationToken cancellationToken = default);
}
