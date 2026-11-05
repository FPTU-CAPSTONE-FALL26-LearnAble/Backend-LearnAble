namespace LearnAble.BE.Services.Exceptions;

public sealed class AccessDeniedException(string message) : Exception(message);
