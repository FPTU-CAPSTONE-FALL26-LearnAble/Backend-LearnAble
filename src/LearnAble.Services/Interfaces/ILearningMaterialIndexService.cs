namespace LearnAble.BE.Services.Interfaces;

public interface ILearningMaterialIndexService
{
    Task IndexAsync(Guid materialId, CancellationToken ct = default);
}
