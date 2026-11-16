namespace LearnAble.BE.API.Realtime;

public sealed class ExamRoomOriginMiddleware(RequestDelegate next, IConfiguration configuration)
{
    public async Task InvokeAsync(HttpContext context)
    {
        // Browsers do not enforce CORS on WebSockets. Apply the same origin boundary to the hub's upgrade requests.
        if (context.Request.Path.StartsWithSegments(ExamRoomsHub.Path) && context.Request.Headers.TryGetValue("Origin", out var values))
        {
            var origin = values.ToString();
            var sameOrigin = $"{context.Request.Scheme}://{context.Request.Host}";
            var allowed = configuration.GetSection("Realtime:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
            if (values.Count != 1 || (!string.Equals(origin, sameOrigin, StringComparison.OrdinalIgnoreCase) &&
                !allowed.Contains(origin, StringComparer.OrdinalIgnoreCase)))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
        }
        await next(context);
    }
}
