namespace LearnAble.BE.Services.Exceptions;

public class DuplicateDisplayOrderException : Exception
{
    public DuplicateDisplayOrderException(short displayOrder)
        : base($"Display order '{displayOrder}' is already used by another option of this question.")
    {
    }
}
