namespace LearnAble.BE.Services.Exceptions;

public class TopicNotFoundException : Exception
{
    public TopicNotFoundException(Guid topicId)
        : base($"Topic '{topicId}' does not exist.")
    {
    }
}
