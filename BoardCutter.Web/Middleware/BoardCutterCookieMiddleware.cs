using CookieHeaderValue = Microsoft.Net.Http.Headers.CookieHeaderValue;

namespace BoardCutter.Web.Middleware
{
    /// <summary>
    /// Gives every visitor a "BoardCutter" cookie holding a GUID. BoardCutterAuthenticationHandler
    /// turns it into an anonymous identity, so anyone can play without registering.
    /// </summary>
    public class BoardCutterCookieMiddleware
    {
        private readonly RequestDelegate _next;
        private const string CookieName = "BoardCutter";

        public BoardCutterCookieMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (!context.Request.Cookies.ContainsKey(CookieName))
            {
                var cookieValue = Guid.NewGuid().ToString();

                context.Response.Cookies.Append(CookieName, cookieValue, new CookieOptions
                {
                    HttpOnly = true,
                    Secure = false, // Non-secure as requested
                    SameSite = SameSiteMode.Lax,
                    Expires = DateTimeOffset.UtcNow.AddYears(1)
                });

                // Also add it to this request, so the request that creates the cookie is already
                // authenticated. (The client's first call is an API or hub request, not a page load.)
                var existing = context.Request.Headers.Cookie.ToString();
                var added = new CookieHeaderValue(CookieName, cookieValue).ToString();
                context.Request.Headers.Cookie = string.IsNullOrEmpty(existing) ? added : $"{existing}; {added}";
            }

            await _next(context);
        }
    }
}
