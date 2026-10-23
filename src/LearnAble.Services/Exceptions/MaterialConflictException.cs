namespace LearnAble.BE.Services.Exceptions;

public sealed class MaterialConflictException(string message) : Exception(message);
