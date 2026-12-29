using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Sports.Core.Members;
using Sports.Infrastructure.Members;

namespace Sports.Api.Members;

internal static class MemberEndpoints
{
    private const int MaxProfileRequestBytes = 128 * 1024;
    private static readonly Action<ILogger, string, string, Exception?> AuditOperation =
        LoggerMessage.Define<string, string>(LogLevel.Information, new EventId(1, "MemberOperationCompleted"),
            "Administrator completed member operation {Method} {RouteTemplate}.");

    internal static void MapMembers(WebApplication app)
    {
        var group = app.MapGroup("/api/members").RequireAuthorization().AddEndpointFilter(ProtectResponseAsync);
        var athletes = group.MapGroup("/athletes");
        athletes.MapGet("", async (MemberStore store, CancellationToken token) =>
            Results.Ok(await store.ListAthletesAsync(token)));
        athletes.MapGet("/{id:guid}", FindAthleteAsync);
        athletes.MapPost("", (AthleteInput input, MemberStore store, TimeProvider clock, CancellationToken token) =>
            SaveAthleteAsync(null, input, store, clock, token)).ProtectWrite(MaxProfileRequestBytes);
        athletes.MapPut("/{id:guid}", (Guid id, AthleteInput input, MemberStore store, TimeProvider clock, CancellationToken token) =>
            SaveAthleteAsync(id, input, store, clock, token)).ProtectWrite(MaxProfileRequestBytes);
        MemberPhotoEndpoints.Map(athletes);

        var guardians = group.MapGroup("/guardians");
        guardians.MapGet("", async (MemberStore store, CancellationToken token) =>
            Results.Ok(await store.ListGuardiansAsync(token)));
        guardians.MapGet("/{id:guid}", async (Guid id, MemberStore store, CancellationToken token) =>
            await store.FindGuardianAsync(id, token) is { } guardian ? Results.Ok(guardian) : Results.NotFound());
        guardians.MapPost("", (GuardianInput input, MemberStore store, CancellationToken token) =>
            SaveGuardianAsync(null, input, store, token)).ProtectWrite(MaxProfileRequestBytes);
        guardians.MapPut("/{id:guid}", (Guid id, GuardianInput input, MemberStore store, CancellationToken token) =>
            SaveGuardianAsync(id, input, store, token)).ProtectWrite(MaxProfileRequestBytes);
    }

    internal static void ProtectWrite(this RouteHandlerBuilder builder, int maxRequestBytes) =>
        builder.AddEndpointFilter(CheckAntiforgeryAsync)
            .WithMetadata(new RequestSizeLimitAttribute(maxRequestBytes));

    private static async ValueTask<object?> ProtectResponseAsync(
        EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        httpContext.Response.Headers.CacheControl = "no-store";
        var result = await next(context);

        // Log the route template, not concrete IDs, request paths, or account details.
        if (result is (IStatusCodeHttpResult { StatusCode: >= 200 and < 300 } or IFileHttpResult) &&
            httpContext.GetEndpoint() is RouteEndpoint { RoutePattern.RawText: { } template })
        {
            var logger = httpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("Sports.Api.Members.Audit");
            AuditOperation(logger, httpContext.Request.Method, template, null);
        }

        return result;
    }

    private static async ValueTask<object?> CheckAntiforgeryAsync(
        EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        var antiforgery = httpContext.RequestServices.GetRequiredService<IAntiforgery>();
        if (!await antiforgery.IsRequestValidAsync(httpContext))
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid request token.");
        }

        return await next(context);
    }

    private static async Task<IResult> FindAthleteAsync(
        Guid id, MemberStore store, TimeProvider clock, CancellationToken cancellationToken)
    {
        var profile = await store.FindAthleteAsync(id, MemberRules.ClubDate(clock.GetUtcNow()), cancellationToken);
        return profile is null ? Results.NotFound() : Results.Ok(profile);
    }

    private static async Task<IResult> SaveAthleteAsync(
        Guid? id, AthleteInput input, MemberStore store, TimeProvider clock, CancellationToken cancellationToken)
    {
        var today = MemberRules.ClubDate(clock.GetUtcNow());
        var errors = MemberRules.ValidateAthlete(input, today);
        if (errors.Count != 0)
        {
            return Results.ValidationProblem(errors);
        }

        var result = await store.SaveAthleteAsync(id, input, cancellationToken);
        if (result.Status != MemberWriteStatus.Saved)
        {
            return FailedWrite(result.Status);
        }

        var profile = await store.FindAthleteAsync(result.Id, today, cancellationToken);
        return id is null ? Results.Created($"/api/members/athletes/{result.Id}", profile) : Results.Ok(profile);
    }

    private static async Task<IResult> SaveGuardianAsync(
        Guid? id, GuardianInput input, MemberStore store, CancellationToken cancellationToken)
    {
        var errors = MemberRules.ValidateGuardian(input);
        if (errors.Count != 0)
        {
            return Results.ValidationProblem(errors);
        }

        var result = await store.SaveGuardianAsync(id, input, cancellationToken);
        if (result.Status != MemberWriteStatus.Saved)
        {
            return FailedWrite(result.Status);
        }

        var guardian = await store.FindGuardianAsync(result.Id, cancellationToken);
        return id is null ? Results.Created($"/api/members/guardians/{result.Id}", guardian) : Results.Ok(guardian);
    }

    private static IResult FailedWrite(MemberWriteStatus status) => status switch
    {
        MemberWriteStatus.NotFound => Results.NotFound(),
        MemberWriteStatus.GuardiansNotFound => Results.ValidationProblem(
            new Dictionary<string, string[]>(StringComparer.Ordinal) { ["guardians"] = ["Select an existing guardian."] }),
        _ => Results.Problem(statusCode: StatusCodes.Status409Conflict,
            title: "A document already exists or the record changed. Review the details and try again."),
    };
}
