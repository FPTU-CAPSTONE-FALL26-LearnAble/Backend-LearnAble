namespace LearnAble.BE.Services.Exceptions;

public class EntityNotFoundException : Exception
{
    public EntityNotFoundException(string entityName, Guid id)
        : base($"{entityName} '{id}' does not exist.")
    {
    }
}
