using LearnAble.BE.Services.Interfaces;
namespace LearnAble.BE.API.Tenancy;
public sealed class HttpQuestionAccessContext(IHttpContextAccessor accessor) : IQuestionAccessContext
{
    public bool CanViewAnswers => accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user
        && (user.IsInRole("Lecturer") || user.IsInRole("Admin") || user.IsInRole("Examiner"));
}
