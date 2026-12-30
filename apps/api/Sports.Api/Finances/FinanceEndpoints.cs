using Sports.Api.Members;
using Sports.Core.Finances;
using Sports.Core.Members;
using Sports.Infrastructure.Finances;

namespace Sports.Api.Finances;

internal static class FinanceEndpoints
{
    private const int MaxWriteBytes = 8 * 1024;
    private static readonly Action<ILogger, string, string, Exception?> AuditWrite =
        LoggerMessage.Define<string, string>(LogLevel.Information, new EventId(1, "FinanceWriteCompleted"),
            "Administrator completed financial configuration operation {Method} {RouteTemplate}.");

    internal static void MapFinances(WebApplication app)
    {
        var group = app.MapGroup("/api/finances").RequireAuthorization()
            .AddEndpointFilter(ProtectResponseAsync);
        BillingEndpoints.Map(group);
        var plans = group.MapGroup("/plans");
        plans.MapGet("", async (FinanceStore store, TimeProvider clock, CancellationToken token) =>
            Results.Ok(await store.ListPlansAsync(Today(clock), token)));
        plans.MapGet("/{id:guid}", async (Guid id, FinanceStore store, TimeProvider clock, CancellationToken token) =>
            await store.FindPlanAsync(id, Today(clock), token) is { } plan ? Results.Ok(plan) : Results.NotFound());
        plans.MapPost("", CreatePlanAsync).ProtectWrite(MaxWriteBytes);
        plans.MapPut("/{id:guid}", UpdatePlanAsync).ProtectWrite(MaxWriteBytes);
        plans.MapPut("/{id:guid}/rates/{effectiveFrom}", AddRateAsync).ProtectWrite(MaxWriteBytes);
        plans.MapGet("/{id:guid}/rate-impact/{effectiveFrom}", async
            (Guid id, DateOnly effectiveFrom, FinanceStore store, CancellationToken token) =>
                await store.CountRateImpactAsync(id, effectiveFrom, token) is { } count
                    ? Results.Ok(new { assignedAthleteCount = count }) : Results.NotFound());

        var membership = group.MapGroup("/athletes/{id:guid}/membership");
        membership.MapGet("", async (Guid id, FinanceStore store, TimeProvider clock, CancellationToken token) =>
            await store.FindMembershipAsync(id, Today(clock), token) is { } record
                ? Results.Ok(record) : Results.NotFound());
        membership.MapPut("/{effectiveFrom}", AddMembershipAsync).ProtectWrite(MaxWriteBytes);
    }

    private static async ValueTask<object?> ProtectResponseAsync(
        EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        http.Response.Headers.CacheControl = "no-store";
        var result = await next(context);
        var method = http.Request.Method;
        if ((HttpMethods.IsPost(method) || HttpMethods.IsPut(method)) &&
            result is IStatusCodeHttpResult { StatusCode: >= 200 and < 300 } &&
            http.GetEndpoint() is RouteEndpoint { RoutePattern.RawText: { } route })
        {
            var logger = http.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("Sports.Api.Finances.Audit");
            AuditWrite(logger, method, route, null);
        }

        return result;
    }

    private static async Task<IResult> CreatePlanAsync(
        CreatePlanInput input, FinanceStore store, TimeProvider clock, CancellationToken token)
    {
        var errors = FinanceRules.Validate(input);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var id = input.Id!.Value;
        var today = Today(clock);
        var status = await store.CreatePlanAsync(id, input, today, token);
        return status == FinanceWriteStatus.Saved
            ? Results.Created($"/api/finances/plans/{id}", await store.FindPlanAsync(id, today, token))
            : Problem(status);
    }

    private static async Task<IResult> UpdatePlanAsync(
        Guid id, PlanDetailsInput input, FinanceStore store, TimeProvider clock, CancellationToken token)
    {
        var errors = FinanceRules.Validate(input);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var status = await store.UpdatePlanAsync(id, input, token);
        return status == FinanceWriteStatus.Saved
            ? Results.Ok(await store.FindPlanAsync(id, Today(clock), token)) : Problem(status);
    }

    private static async Task<IResult> AddRateAsync(
        Guid id, DateOnly effectiveFrom, PlanRateInput input, FinanceStore store, TimeProvider clock, CancellationToken token)
    {
        var errors = FinanceRules.Validate(input);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var today = Today(clock);
        var status = await store.AddPlanRateAsync(id, effectiveFrom, input, today, token);
        return status == FinanceWriteStatus.Saved
            ? Results.Ok(await store.FindPlanAsync(id, today, token)) : Problem(status);
    }

    private static async Task<IResult> AddMembershipAsync(
        Guid id, DateOnly effectiveFrom, MembershipInput input, FinanceStore store, TimeProvider clock, CancellationToken token)
    {
        var errors = FinanceRules.Validate(input);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var today = Today(clock);
        var status = await store.AddMembershipAsync(id, effectiveFrom, input, today, token);
        return status == FinanceWriteStatus.Saved
            ? Results.Ok(await store.FindMembershipAsync(id, today, token)) : Problem(status);
    }

    private static DateOnly Today(TimeProvider clock) => MemberRules.ClubDate(clock.GetUtcNow());

    private static IResult Problem(FinanceWriteStatus status) => status switch
    {
        FinanceWriteStatus.NotFound => Results.NotFound(),
        FinanceWriteStatus.PastEffectiveDate => Results.ValidationProblem(
            new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["effectiveFrom"] = ["Use today or a future date in the club timezone."],
            }),
        FinanceWriteStatus.IneligiblePlan => Results.Problem(statusCode: 409,
            title: "Plan unavailable.", detail: "Choose a non-archived plan with a rate in effect on the selected date."),
        FinanceWriteStatus.ImpactChanged => Results.Problem(statusCode: 409,
            title: "Assignment count changed.", detail: "Review the updated impact before confirming the rate."),
        _ => Results.Problem(statusCode: 409,
            title: "Financial configuration conflict.", detail: "Reload the configuration and choose an available effective date for a new entry."),
    };
}
