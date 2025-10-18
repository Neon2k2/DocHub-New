using System.Security.Claims;
using DocHub.Core.Interfaces;
using Microsoft.AspNetCore.Http;

namespace DocHub.Application.Middleware;

public class SessionActivityMiddleware
{
    private readonly RequestDelegate _next;

    public SessionActivityMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ISessionManagementService sessionService)
    {
        if (context.User?.Identity?.IsAuthenticated == true)
        {
            var sessionIdClaim = context.User.FindFirst("SessionId")?.Value;
            if (Guid.TryParse(sessionIdClaim, out var sessionId))
            {
                var ip = context.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
                var ua = context.Request.Headers["User-Agent"].ToString();
                try
                {
                    await sessionService.UpdateSessionActivityAsync(sessionId, ip, ua);
                }
                catch
                {
                }
            }
        }

        await _next.Invoke(context);
    }
}


