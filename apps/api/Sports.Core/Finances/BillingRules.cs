using Sports.Core.Members;

namespace Sports.Core.Finances;

/// <summary>Club-local date and monetary rules for monthly billing.</summary>
public static class BillingRules
{
    /// <summary>Largest amount supported by the financial numeric columns.</summary>
    public const decimal MaximumAmount = 999999999999.99m;

    /// <summary>Converts a date to the first day of its month.</summary>
    public static DateOnly Month(DateOnly date) => new(date.Year, date.Month, 1);

    /// <summary>Determines the ordinary or late-enrollment due date.</summary>
    public static DateOnly DueDate(DateOnly period, DateOnly enrolled, int dueDay)
    {
        var ordinary = period.AddDays(Math.Min(dueDay, DateTime.DaysInMonth(period.Year, period.Month)) - 1);
        return Month(enrolled) == period && enrolled > ordinary ? enrolled.AddDays(7) : ordinary;
    }

    /// <summary>Counts recurring weekly slots before and after the enrollment cutoff (inclusive).</summary>
    public static (int Total, int Remaining) Sessions(DateOnly period, DateOnly enrolled,
        IReadOnlyList<RecurringTrainingSlot> slots)
    {
        var total = 0;
        var remaining = 0;
        var days = DateTime.DaysInMonth(period.Year, period.Month);
        for (var offset = 0; offset < days; offset++)
        {
            var day = period.AddDays(offset);
            var weekday = ((int)day.DayOfWeek + 6) % 7 + 1;
            var count = slots.Count(slot => slot.Day == weekday);
            total += count;
            if (day >= enrolled)
            {
                remaining += count;
            }
        }

        return (total, remaining);
    }

    /// <summary>Rounds the session ratio once, to cents, with midpoint values rounded away from zero.</summary>
    public static decimal Prorate(decimal rate, int remaining, int total) =>
        decimal.Round(rate * remaining / total, 2, MidpointRounding.AwayFromZero);

    /// <summary>Validates monetary range and scale without silently rounding submitted values.</summary>
    public static bool IsValidAmount(decimal amount) =>
        amount is > 0 and <= MaximumAmount && decimal.Round(amount, 2) == amount;

    /// <summary>Derives a charge's mutually exclusive collection state.</summary>
    public static string State(bool paid, bool suspended, DateOnly dueDate, DateOnly today)
    {
        if (paid)
        {
            return "paid";
        }

        if (suspended)
        {
            return "suspended";
        }

        return dueDate < today ? "overdue" : "pending";
    }
}
