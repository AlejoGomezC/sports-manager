using System.Net.Mail;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sports.Infrastructure.Authentication;

namespace Sports.Api.Authentication;

internal static class AuthEndpoints
{
    private const string Administrator = "Administrator";
    private const string LoginPolicy = "administrator-login";
    private const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);

    internal static void AddAuthentication(WebApplicationBuilder builder)
    {
        var development = builder.Environment.IsDevelopment();
        var securePolicy = development ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        builder.Services.AddSingleton(TimeProvider.System);
        AdministratorStore.Register(builder.Services);
        builder.Services.AddAuthentication(Scheme).AddCookie(options =>
        {
            options.Cookie.Name = development ? "SportsManager.Session" : "__Host-SportsManager.Session";
            options.Cookie.HttpOnly = true;
            options.Cookie.Path = "/";
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = securePolicy;
            options.ExpireTimeSpan = Lifetime;
            options.SlidingExpiration = false;
            options.Events.OnValidatePrincipal = ValidateSessionAsync;
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });
        var administratorPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireRole(Administrator).Build();
        builder.Services.AddAuthorizationBuilder().SetDefaultPolicy(administratorPolicy).SetFallbackPolicy(administratorPolicy);
        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-Sports-CSRF";
            options.Cookie.Name = development ? "SportsManager.Antiforgery" : "__Host-SportsManager.Antiforgery";
            options.Cookie.Path = "/";
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = securePolicy;
        });
        // Shared limit for the single account; does not depend on spoofable network headers.
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddFixedWindowLimiter(LoginPolicy, limiter =>
            {
                limiter.PermitLimit = 10;
                limiter.Window = TimeSpan.FromMinutes(1);
                limiter.QueueLimit = 0;
            });
        });
    }

    internal static void MapAuthentication(WebApplication app)
    {
        var group = app.MapGroup("/api/auth").AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });

        group.MapGet("/csrf", (HttpContext context, IAntiforgery antiforgery) =>
            Results.Ok(new { token = antiforgery.GetAndStoreTokens(context).RequestToken })).AllowAnonymous();
        group.MapPost("/login", SignInAsync).AllowAnonymous().RequireRateLimiting(LoginPolicy)
            .WithMetadata(new RequestSizeLimitAttribute(4096));
        group.MapGet("/session", (ClaimsPrincipal user) => Results.Ok(new { email = user.Identity!.Name }));
        group.MapPost("/logout", SignOutAsync);
    }

    internal static bool ValidEmail(string? email) =>
        email is { Length: > 0 and <= 254 } &&
        MailAddress.TryCreate(email, out var address) && address.Address == email;

    private static async Task<IResult> SignInAsync(
        LoginRequest request, HttpContext context, IAntiforgery antiforgery,
        AdministratorStore store, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid request token.");
        }

        if (context.User.Identity?.IsAuthenticated == true)
        {
            return Results.Conflict();
        }

        var email = request.Email?.Trim();
        if (!ValidEmail(email) || request.Password is not { Length: > 0 and <= 128 })
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Enter a valid email and password.");
        }

        var now = clock.GetUtcNow();
        var expires = now.Add(Lifetime);
        var session = await store.SignInAsync(email!, request.Password, now, expires, cancellationToken);
        if (session is null)
        {
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid email or password.");
        }

        // The protected ticket contains only a session ID. Authorization uses the live store.
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, session.Value.ToString())], Scheme);
        await context.SignInAsync(Scheme, new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true, IssuedUtc = now, ExpiresUtc = expires });
        return Results.NoContent();
    }

    private static async Task<IResult> SignOutAsync(
        HttpContext context, IAntiforgery antiforgery, AdministratorStore store, CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid request token.");
        }

        if (Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            await store.RevokeAsync(id, cancellationToken);
        }

        await context.SignOutAsync(Scheme);
        return Results.NoContent();
    }

    private static async Task ValidateSessionAsync(CookieValidatePrincipalContext context)
    {
        if (Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            var services = context.HttpContext.RequestServices;
            var email = await services.GetRequiredService<AdministratorStore>().FindSessionAsync(
                id, services.GetRequiredService<TimeProvider>().GetUtcNow(), context.HttpContext.RequestAborted);
            if (email is not null)
            {
                var identity = new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, email),
                     new Claim(ClaimTypes.Role, Administrator)], Scheme);
                context.ReplacePrincipal(new ClaimsPrincipal(identity));
                return;
            }
        }

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(Scheme);
    }

    private sealed record LoginRequest(string? Email, string? Password);
}
