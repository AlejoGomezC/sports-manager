using Sports.Core.Members;
using Sports.Infrastructure.Finances;

namespace Sports.Api.Finances;

internal sealed record BillingSettings(int DueDay)
{
    internal static BillingSettings Read(IConfiguration config)
    {
        var dueDay = config.GetValue("Billing:DueDay", 15);
        if (dueDay is < 1 or > 31)
        {
            throw new InvalidOperationException("Billing:DueDay must be between 1 and 31.");
        }

        return new BillingSettings(dueDay);
    }
}

internal sealed class MonthlyBillingWorker(
    IServiceScopeFactory scopes, TimeProvider clock, BillingSettings settings,
    ILogger<MonthlyBillingWorker> logger) : BackgroundService
{
    private static readonly Action<ILogger, Exception?> Retry =
        LoggerMessage.Define(LogLevel.Warning, new EventId(1, "BillingCycleRetry"),
            "The automatic billing cycle could not finish. It will retry on the next tick.");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15), clock);
        do
        {
            try
            {
                while (await NextAsync(stoppingToken))
                {
                    stoppingToken.ThrowIfCancellationRequested();
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception) when (exception is BillingConflictException or InvalidOperationException or
                System.Data.Common.DbException or Microsoft.EntityFrameworkCore.DbUpdateException)
            {
                // Report the operation, not DTOs, database error details or athlete identifiers.
                Retry(logger, null);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task<bool> NextAsync(CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<BillingStore>();
        var now = clock.GetUtcNow();
        return await store.ProcessNextPeriodAsync(MemberRules.ClubDate(now), now, settings.DueDay, token);
    }
}
