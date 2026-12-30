using Sports.Api.Members;
using Sports.Core.Finances;
using Sports.Core.Members;
using Sports.Infrastructure.Finances;

namespace Sports.Api.Finances;

internal static class BillingEndpoints
{
    private const int MaxRequestBytes = 16 * 1024;
    private static readonly string[] PaymentMethods = ["cash", "transfer", "card", "other"];

    internal static void Map(RouteGroupBuilder group)
    {
        var billing = group.MapGroup("")
            .AddEndpointFilter(async (context, next) =>
            {
                try
                {
                    return await next(context);
                }
                catch (BillingConflictException conflict)
                {
                    return Results.Problem(statusCode: conflict.NotFound ? 404 : 409, detail: conflict.Message);
                }
            });
        billing.MapGet("/collections/{period}", CollectionsAsync);
        billing.MapPost("/collections/{period}/generate", GenerateAsync).ProtectWrite(MaxRequestBytes);
        billing.MapGet("/athletes/{id:guid}/billing", async (Guid id, BillingStore store, TimeProvider clock, CancellationToken token) =>
            Results.Ok(await store.HistoryAsync(id, MemberRules.ClubDate(clock.GetUtcNow()), token)));
        billing.MapGet("/athletes/{id:guid}/charge-preview/{period}", PreviewAsync);
        billing.MapPut("/athletes/{id:guid}/charges/{period}", AddChargeAsync).ProtectWrite(MaxRequestBytes);
        billing.MapPut("/charges/{id:guid}/suspension", SuspendChargeAsync).ProtectWrite(MaxRequestBytes);
        billing.MapPost("/athletes/{id:guid}/payments", PayAsync).ProtectWrite(MaxRequestBytes);
    }

    private static async Task<IResult> CollectionsAsync(
        DateOnly period, BillingStore store, TimeProvider clock, CancellationToken token) =>
        ValidPeriod(period)
            ? Results.Ok(await store.CollectionsAsync(period, MemberRules.ClubDate(clock.GetUtcNow()), token))
            : Invalid("period", "A billing period must be the first day of a supported month.");

    private static async Task<IResult> GenerateAsync(DateOnly period, BillingStore store,
        TimeProvider clock, BillingSettings settings, CancellationToken token)
    {
        var now = clock.GetUtcNow();
        return ValidPeriod(period) && period <= BillingRules.Month(MemberRules.ClubDate(now))
            ? Results.Ok(new { created = await store.GenerateAsync(period, now, settings.DueDay, token) })
            : Invalid("period", "Select a current or past billing month.");
    }

    private static async Task<IResult> PreviewAsync(Guid id, DateOnly period, BillingStore store,
        BillingSettings settings, CancellationToken token) =>
        ValidPeriod(period)
            ? Results.Ok(await store.PreviewAsync(id, period, settings.DueDay, token))
            : Invalid("period", "A billing period must be the first day of a supported month.");

    private static async Task<IResult> AddChargeAsync(Guid id, DateOnly period, ChargeInput input,
        BillingStore store, TimeProvider clock, BillingSettings settings, CancellationToken token)
    {
        var now = clock.GetUtcNow();
        var today = MemberRules.ClubDate(now);
        if (!ValidPeriod(period) || period > BillingRules.Month(today))
        {
            return Invalid("period", "Select a current or past billing month.");
        }

        if (input.Amount is { } amount && !BillingRules.IsValidAmount(amount))
        {
            return Invalid("amount", "Enter a positive COP amount with up to two decimal places.");
        }

        if (input.ExpectedAmount is { } expected &&
            (input.ExpectedDueDate is null || (expected != 0 && !BillingRules.IsValidAmount(expected))))
        {
            return Invalid("expectedAmount", "Enter a valid previously previewed amount and due date.");
        }

        if (!ValidOptionalReason(input.Reason) || (input.Amount is null && !string.IsNullOrWhiteSpace(input.Reason)))
        {
            return Invalid("reason", "An adjustment reason requires an amount and may contain up to 500 characters.");
        }

        return Results.Ok(await store.AddChargeAsync(id, period, input, today, now, settings.DueDay, token));
    }

    private static async Task<IResult> SuspendChargeAsync(Guid id, ChargeSuspensionInput input,
        BillingStore store, TimeProvider clock, CancellationToken token)
    {
        if (!ValidOptionalReason(input.Reason) || string.IsNullOrWhiteSpace(input.Reason))
        {
            return Invalid("reason", "Enter a suspension reason of up to 500 characters.");
        }

        var now = clock.GetUtcNow();
        return Results.Ok(await store.SuspendChargeAsync(id, input.Reason.Trim(), MemberRules.ClubDate(now), now, token));
    }

    private static async Task<IResult> PayAsync(Guid id, PaymentInput input,
        BillingStore store, TimeProvider clock, BillingSettings settings, CancellationToken token)
    {
        var now = clock.GetUtcNow();
        var today = MemberRules.ClubDate(now);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (input.Id == Guid.Empty)
        {
            errors["id"] = ["A payment request identifier is required."];
        }

        if (input.TransactionDate == default || input.TransactionDate > today)
        {
            errors["transactionDate"] = ["Enter the actual receipt date, which cannot be in the future."];
        }

        if (!BillingRules.IsValidAmount(input.Amount))
        {
            errors["amount"] = ["Enter a positive COP amount with up to two decimal places."];
        }

        if (!PaymentMethods.Contains(input.Method, StringComparer.Ordinal))
        {
            errors["method"] = ["Select an accepted payment method."];
        }

        if (input.Periods is not { Length: > 0 and <= 120 } periods || periods.Any(period => !ValidPeriod(period)) ||
            periods.Distinct().Count() != periods.Length)
        {
            errors["periods"] = ["Select between one and 120 distinct billing periods."];
        }
        else if (input.ExpectedCharges is { } quoted &&
            (quoted.Length != periods.Length || quoted.Any(item => item is null ||
                !BillingRules.IsValidAmount(item.Amount) || item.DueDate < item.Period) ||
                !quoted.Select(item => item.Period).Order().SequenceEqual(periods.Order())))
        {
            errors["expectedCharges"] = ["Review each selected charge and its exact amount and due date."];
        }

        return errors.Count > 0
            ? Results.ValidationProblem(errors)
            : Results.Ok(await store.RegisterPaymentAsync(id, input, today, now, settings.DueDay, token));
    }

    private static bool ValidPeriod(DateOnly period) => period.Day == 1 && period.Year is > 1 and < 9999;

    private static bool ValidOptionalReason(string? reason) =>
        reason is null || (reason.Trim().Length <= 500 && !reason.Contains('\0'));

    private static IResult Invalid(string key, string error) =>
        Results.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal) { [key] = [error] });
}
