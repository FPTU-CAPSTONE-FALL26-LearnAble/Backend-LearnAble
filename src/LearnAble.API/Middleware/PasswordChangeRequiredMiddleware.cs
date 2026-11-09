using LearnAble.BE.API.Models.Common;
using Microsoft.AspNetCore.Authorization;
namespace LearnAble.BE.API.Middleware;

[AttributeUsage(AttributeTargets.Method)]
public sealed class AllowPasswordChangeAttribute : Attribute { }

public sealed class PasswordChangeRequiredMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var endpoint = context.GetEndpoint();
        if (context.User.Identity?.IsAuthenticated == true && context.User.FindFirst("must_change_password")?.Value == "true" &&
            endpoint is not null && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null && endpoint.Metadata.GetMetadata<AllowPasswordChangeAttribute>() is null)
        {
            context.Response.StatusCode = 403;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail("Change your password before continuing.", new List<string> { "PASSWORD_CHANGE_REQUIRED" }));
            return;
        }
        await next(context);
    }
}
