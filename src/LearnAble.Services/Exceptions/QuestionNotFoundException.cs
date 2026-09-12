namespace LearnAble.BE.Services.Exceptions;

public class QuestionNotFoundException : Exception
{
    public QuestionNotFoundException(Guid questionId)
        : base($"Question '{questionId}' does not exist.")
    {
    }
}
