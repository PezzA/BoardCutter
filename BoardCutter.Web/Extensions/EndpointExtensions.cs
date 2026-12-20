using System.Security.Claims;

using Auth0.AspNetCore.Authentication;

using BoardCutter.Engine;
using BoardCutter.Games.Abstractions;
using BoardCutter.Web.Authentication;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication;

namespace BoardCutter.Web.Extensions;

public static class EndpointExtensions
{
    /// <summary>JSON endpoints used by the client.</summary>
    public static IEndpointRouteBuilder MapApiEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        // Current user. Anonymous visitors are signed in by the BoardCutter cookie.
        api.MapGet("/me", (ClaimsPrincipal user) => new
        {
            name = user.Identity?.Name,
            isAnonymous = user.Identity?.AuthenticationType == BoardCutterAuthenticationOptions.DefaultScheme
        });

        // Installed game types.
        api.MapGet("/games", (GameModuleRegistry modules) => modules.GameTypes);

        return app;
    }

    /// <summary>Auth0 sign-in and sign-out. Full page navigations, not client routes.</summary>
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/login", () => Results.Challenge(
            new LoginAuthenticationPropertiesBuilder().WithRedirectUri("/").Build(),
            [Auth0Constants.AuthenticationScheme]));

        app.MapGet("/logout", () => Results.SignOut(
            new LogoutAuthenticationPropertiesBuilder().WithRedirectUri("/").Build(),
            [Auth0Constants.AuthenticationScheme, CookieAuthenticationDefaults.AuthenticationScheme]))
            .RequireAuthorization();

        return app;
    }
}
