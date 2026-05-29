namespace User.Service.Middleware;

public sealed class UserIdMiddleware(RequestDelegate next)
{
    public const string UserIdHeader = "X-User-Id";

    // Paths that bypass X-User-Id enforcement (internal service-to-service calls).
    private static bool IsPublicPath(HttpContext context)
    {
        var path = context.Request.Path;
        if (path.StartsWithSegments("/internal")) return true;
        if (path.StartsWithSegments("/swagger")) return true;
        if (path.StartsWithSegments("/health")) return true;

        // POST /users — create user profile (called by Auth Service directly)
        if (context.Request.Method == HttpMethods.Post &&
            (path.Equals("/users") || path.Equals("/users/")))
            return true;

        // GET /users/phone-exists/{phone} — called by Auth Service directly
        if (context.Request.Method == HttpMethods.Get &&
            path.StartsWithSegments("/users/phone-exists"))
            return true;

        return false;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (IsPublicPath(context))
        {
            await next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue(UserIdHeader, out var userIdHeader) ||
            !Guid.TryParse(userIdHeader.ToString(), out var userId))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Missing or invalid X-User-Id." });
            return;
        }

        context.Items[UserIdHeader] = userId;
        await next(context);
    }
}

public static class UserIdMiddlewareExtensions
{
    public static Guid GetUserId(this HttpContext context) =>
        (Guid)context.Items[UserIdMiddleware.UserIdHeader]!;
}
