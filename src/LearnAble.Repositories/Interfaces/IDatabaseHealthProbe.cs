namespace LearnAble.BE.Repositories.Interfaces;

public interface IDatabaseHealthProbe
{
    Task<bool> CanConnectAsync(CancellationToken cancellationToken);
}
