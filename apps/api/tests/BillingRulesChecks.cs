#:project ../Sports.Core/Sports.Core.csproj

using Sports.Core.Finances;
using Sports.Core.Members;

var leap = new DateOnly(2028, 2, 1);
var enrollment = new DateOnly(2028, 2, 29);
RecurringTrainingSlot[] sessions = [new(2, 540, 600), new(2, 600, 660), new(6, 540, 600)];
Equal((14, 2), BillingRules.Sessions(leap, enrollment, sessions), "leap month and enrollment-day inclusion");
Equal((0, 0), BillingRules.Sessions(leap, enrollment, []), "no schedule");
Equal((4, 0), BillingRules.Sessions(leap, enrollment, [new(6, 540, 600)]), "no remaining sessions");
Equal(27142.86m, BillingRules.Prorate(190000m, 2, 14), "decimal ratio");
Equal(0.01m, BillingRules.Prorate(0.01m, 1, 2), "midpoint rounds away from zero");
Equal(new DateOnly(2028, 3, 7), BillingRules.DueDate(leap, enrollment, 15), "late enrollment crosses month");
Equal(new DateOnly(2028, 2, 15), BillingRules.DueDate(leap, new(2028, 2, 15), 15), "enrollment on due day");
Equal(new DateOnly(2027, 2, 28), BillingRules.DueDate(new(2027, 2, 1), new(2026, 1, 1), 31), "short month");
Equal("pending", BillingRules.State(false, false, leap, leap), "pending through due date");
Equal("overdue", BillingRules.State(false, false, leap, leap.AddDays(1)), "overdue after due date");
Equal("paid", BillingRules.State(true, false, leap, leap.AddDays(1)), "payment settles overdue debt");
Equal(new DateOnly(2027, 12, 31), MemberRules.ClubDate(new DateTimeOffset(2028, 1, 1, 4, 59, 59, TimeSpan.Zero)),
    "Bogota still in December");
Equal(new DateOnly(2028, 1, 1), MemberRules.ClubDate(new DateTimeOffset(2028, 1, 1, 5, 0, 0, TimeSpan.Zero)),
    "Bogota January boundary");
var timeline = new BillingAthlete(Guid.Empty, "Fixture", leap, sessions,
    [new(leap, "active", null, null), new(leap.AddDays(1), "suspended", enrollment, "Fixture")]);
Equal<string?>(null, timeline.StatusOn(leap.AddDays(-1)), "unknown before enrollment");
Equal("suspended", timeline.StatusOn(enrollment.AddDays(-1)), "suspension end is exclusive");
Equal("active", timeline.StatusOn(enrollment), "automatic return");
Console.WriteLine("Billing calendar, lifecycle, and decimal rule checks passed.");

static void Equal<T>(T expected, T actual, string scenario)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new InvalidOperationException($"{scenario}: expected {expected}, got {actual}.");
    }
}
