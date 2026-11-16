namespace LearnAble.BE.Services.Interfaces;
public interface IExamSignalService
{
    Task ProcessAsync(DateTimeOffset healthySince, CancellationToken token);
}
