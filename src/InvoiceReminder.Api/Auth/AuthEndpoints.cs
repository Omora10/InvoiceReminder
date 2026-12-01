using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace InvoiceReminder.Api.Auth;

internal static class AuthEndpoints
{
    public const string LoginRateLimitPolicy = "login";

    public sealed record LoginRequest(string? Username, string? Password);

    public sealed record CurrentUser(string Username);

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth");

        group.MapPost("/login", async (LoginRequest request, UserAuthenticator authenticator, HttpContext http, CancellationToken ct) =>
        {
            var errors = LoginRequestValidator.Validate(request);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var user = await authenticator.AuthenticateAsync(request.Username!, request.Password!, ct);
            if (user is null)
            {
                // Mismo mensaje para usuario inexistente y contraseña incorrecta.
                return Results.Problem("Usuario o contraseña incorrectos.", statusCode: StatusCodes.Status401Unauthorized);
            }

            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, user.Id), new Claim(ClaimTypes.Name, user.Username)],
                CookieAuthenticationDefaults.AuthenticationScheme);
            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

            return Results.Ok(new CurrentUser(user.Username));
        })
        .RequireRateLimiting(LoginRateLimitPolicy);

        group.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });

        group.MapGet("/me", (ClaimsPrincipal user) => Results.Ok(new CurrentUser(user.Identity!.Name!)))
            .RequireAuthorization();
    }
}
