namespace LearnAble.BE.Repositories.Queries;

public sealed record Page<T>(List<T> Items, int TotalCount);
