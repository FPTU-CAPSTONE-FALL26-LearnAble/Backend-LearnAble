namespace LearnAble.BE.Repositories.Interfaces;

/// <summary>Unscoped access exclusively for credential verification and refresh-token rotation.</summary>
public interface IAuthenticationRepository<T> : IGenericRepository<T> where T : class { }
