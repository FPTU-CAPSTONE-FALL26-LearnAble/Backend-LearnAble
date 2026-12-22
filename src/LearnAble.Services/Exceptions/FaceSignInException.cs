namespace LearnAble.BE.Services.Exceptions;

public sealed class FaceSignInException(string code, int statusCode, string message) : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
    public static FaceSignInException Unavailable() => new("FACE_UNAVAILABLE", 503, "Face sign-in is unavailable. Use password sign-in.");
    public static FaceSignInException InvalidTicket() => new("FACE_TICKET_INVALID", 401, "Face sign-in ticket is invalid or expired.");
}
