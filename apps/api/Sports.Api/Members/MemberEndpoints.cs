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
        MemberDirectoryEndpoints.Map(group);
        var athletes = group.MapGroup("/athletes");
        athletes.MapGet("", async (MemberStore store, TimeProvider clock, CancellationToken token) =>
            Results.Ok(await store.ListAthletesAsync(MemberRules.ClubDate(clock.GetUtcNow()), token)));
        athletes.MapGet("/{id:guid}", FindAthleteAsync);
        athletes.MapPost("", (AthleteInput input, MemberStore store, TimeProvider clock, CancellationToken token) =>
            SaveAthleteAsync(null, input, store, clock, token)).ProtectWrite(MaxProfileRequestBytes);
        athletes.MapPut("/{id:guid}", (Guid id, AthleteInput input, MemberStore store, TimeProvider clock, CancellationToken token) =>
            SaveAthleteAsync(id, input, store, clock, token)).ProtectWrite(MaxProfileRequestBytes);
        MemberPhotoEndpoints.Map(athletes);

        var contacts = group.MapGroup("/contacts");
        contacts.MapGet("", async (MemberStore store, CancellationToken token) =>
            Results.Ok(await store.ListContactsAsync(token)));
        contacts.MapGet("/{id:guid}", async (Guid id, MemberStore store, CancellationToken token) =>
            await store.FindContactAsync(id, token) is { } contact ? Results.Ok(contact) : Results.NotFound());
        contacts.MapPost("", (RelatedContactInput input, MemberStore store, CancellationToken token) =>
            SaveContactAsync(null, input, store, token)).ProtectWrite(MaxProfileRequestBytes);
        contacts.MapPut("/{id:guid}", (Guid id, RelatedContactInput input, MemberStore store, CancellationToken token) =>
            SaveContactAsync(id, input, store, token)).ProtectWrite(MaxProfileRequestBytes);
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
        var validation = MemberRules.ValidateAthlete(input, today);
        if (id.HasValue && input.Status == "suspended")
        {
            validation.Remove("status");
        }
        if (validation.Count != 0)
        {
            return Results.ValidationProblem(validation);
        }

        var result = await store.SaveAthleteAsync(id, input, today, cancellationToken);
        if (result.Status != MemberWriteStatus.Saved)
        {
            return result.Errors is { } errors ? Results.ValidationProblem(errors) : FailedWrite(result.Status);
        }

        var profile = await store.FindAthleteAsync(result.Id, today, cancellationToken);
        return id is null ? Results.Created($"/api/members/athletes/{result.Id}", profile) : Results.Ok(profile);
    }

    private static async Task<IResult> SaveContactAsync(
        Guid? id, RelatedContactInput input, MemberStore store, CancellationToken cancellationToken)
    {
        var result = await store.SaveContactAsync(id, input, cancellationToken);
        if (result.Status != MemberWriteStatus.Saved)
        {
            return result.Errors is { } errors ? Results.ValidationProblem(errors) : FailedWrite(result.Status);
        }

        var contact = await store.FindContactAsync(result.Id, cancellationToken);
        return id is null ? Results.Created($"/api/members/contacts/{result.Id}", contact) : Results.Ok(contact);
    }

    private static IResult FailedWrite(MemberWriteStatus status) => status switch
    {
        MemberWriteStatus.NotFound => Results.NotFound(),
        MemberWriteStatus.ContactsNotFound => Results.ValidationProblem(
            new Dictionary<string, string[]>(StringComparer.Ordinal) { ["contacts"] = ["Select an existing related contact."] }),
        MemberWriteStatus.GuardianDocumentRequired => Results.ValidationProblem(
            new Dictionary<string, string[]>(StringComparer.Ordinal) { ["contacts"] = ["Each guardian needs a surname and an identification document. Update the contact details first."] }),
        _ => Results.Problem(statusCode: StatusCodes.Status409Conflict,
            title: "A document already exists or the record changed. Review the details and try again."),
    };
}
