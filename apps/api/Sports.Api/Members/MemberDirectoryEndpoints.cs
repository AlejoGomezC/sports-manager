using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Sports.Core.Members;
using Sports.Infrastructure.Members;

namespace Sports.Api.Members;

internal static class MemberDirectoryEndpoints
{
    private const int DirectoryMaxPageSize = 100;
    private const int DirectoryDefaultPageSize = 20;
    private const int ScheduleMaxRequestBytes = 64 * 1024;
    private const string ClockFormat = "HH:mm";

    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/directory", FindMembersAsync);
        group.MapPut("/athletes/{id:guid}/status", UpdateStatusAsync).ProtectWrite(1024);
        group.MapGet("/athletes/{id:guid}/lifecycle", GetLifecycleAsync);
        group.MapPut("/athletes/{id:guid}/suspension", SuspendAsync).ProtectWrite(4096);
        group.MapGet("/athletes/{id:guid}/schedule", GetScheduleAsync);
        group.MapPut("/athletes/{id:guid}/schedule", UpdateScheduleAsync).ProtectWrite(ScheduleMaxRequestBytes);
    }

    private static async Task<IResult> FindMembersAsync(
        [AsParameters] DirectoryParameters parameters,
        MemberDirectoryStore store,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var request = parameters.ToQuery();
        var errors = ValidateFilters(parameters, request);
        if (errors.Count != 0)
        {
            return Results.ValidationProblem(errors);
        }

        return Results.Ok(await store.FindMembersAsync(request, MemberRules.ClubDate(clock.GetUtcNow()), cancellationToken));
    }

    private static Dictionary<string, string[]> ValidateFilters(DirectoryParameters parameters, MemberDirectoryQuery request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (request.Search is { Length: > 200 } || request.Search?.Contains('\0') == true)
        {
            errors["q"] = ["Enter up to 200 characters to search."];
        }

        if (!ValidBasicFilters(request))
        {
            errors["filters"] = ["Select valid status, age, and document type filters."];
        }

        if (request.EnrolledFrom > request.EnrolledTo)
        {
            errors["enrollment"] = ["Choose an enrollment end date on or after the start date."];
        }

        if (!ValidPaging(request))
        {
            errors["page"] = ["Select a valid sort order, page number, and page size."];
        }

        if (!ValidTrainingFilters(parameters, request))
        {
            errors["training"] = ["Select a valid schedule classification, weekday, and ascending time range."];
        }

        return errors;
    }

    private static bool ValidBasicFilters(MemberDirectoryQuery request) =>
        request.Status is (null or "active" or "inactive" or "suspended") &&
        request.Age is (null or "minor" or "adult") &&
        (request.DocumentType is null || MemberRules.IsDocumentType(request.DocumentType));

    private static bool ValidPaging(MemberDirectoryQuery request) =>
        request.Page >= 1 && request.PageSize is >= 1 and <= DirectoryMaxPageSize &&
        request.Sort is "name" or "name-desc" or "enrollment" or "enrollment-desc" or "age" or "age-desc";

    private static bool ValidTrainingFilters(DirectoryParameters parameters, MemberDirectoryQuery request) =>
        request.Schedule is (null or "weekday" or "weekend" or "both" or "none") &&
        request.Days.All(day => day is >= 1 and <= 7) &&
        (parameters.TrainingFrom is null || request.TrainingFrom is < RecurringTrainingRules.MinutesPerDay) &&
        (parameters.TrainingTo is null || request.TrainingTo is > 0) &&
        !(request.TrainingFrom >= request.TrainingTo);

    private static async Task<IResult> UpdateStatusAsync(
        Guid id, StatusInput input, MemberDirectoryStore store, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (input.Status is not ("active" or "inactive"))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["status"] = ["Choose Active or Inactive."],
            });
        }

        var today = MemberRules.ClubDate(clock.GetUtcNow());
        var change = new AthleteLifecycleChange(today, input.Status, null, null);
        return await store.SetStatusAsync(id, today, change, cancellationToken) == MemberWriteStatus.Saved
            ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> GetLifecycleAsync(
        Guid id, MemberDirectoryStore store, TimeProvider clock, CancellationToken cancellationToken) =>
        await store.ReadLifecycleAsync(id, MemberRules.ClubDate(clock.GetUtcNow()), cancellationToken) is { } lifecycle
            ? Results.Ok(lifecycle) : Results.NotFound();

    private static async Task<IResult> SuspendAsync(
        Guid id, SuspensionInput input, MemberDirectoryStore store, TimeProvider clock, CancellationToken cancellationToken)
    {
        var today = MemberRules.ClubDate(clock.GetUtcNow());
        var reason = input.Reason?.Trim();
        if (input.StartDate is not { } start || start < today || input.ReturnDate <= start ||
            reason is not { Length: > 0 and <= 500 } || reason.Contains('\0'))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["suspension"] = ["Use a start date from today onward, an optional later return date, and a reason of up to 500 characters."],
            });
        }

        var change = new AthleteLifecycleChange(start, "suspended", input.ReturnDate, reason);
        var result = await store.SetStatusAsync(id, today, change, cancellationToken);
        if (result == MemberWriteStatus.NotFound)
        {
            return Results.NotFound();
        }

        if (result == MemberWriteStatus.Conflict)
        {
            return Results.Problem(statusCode: 409, title: "Suspension conflicts with the lifecycle.",
                detail: "Choose an active period that does not overlap another recorded status change.");
        }

        return Results.Ok(await store.ReadLifecycleAsync(id, today, cancellationToken));
    }

    private static async Task<IResult> GetScheduleAsync(Guid id, MemberDirectoryStore store, CancellationToken cancellationToken)
    {
        var schedule = await store.ReadScheduleAsync(id, cancellationToken);
        return schedule is null ? Results.NotFound() : Results.Ok(ToResponse(schedule));
    }

    private static async Task<IResult> UpdateScheduleAsync(
        Guid id, ScheduleInput input, MemberDirectoryStore store, CancellationToken cancellationToken)
    {
        if (input.Slots is null)
        {
            return InvalidSlots("Provide a slots list, or an empty list to clear the schedule.");
        }

        var slots = input.Slots.Select(slot => new RecurringTrainingSlot(
            slot?.Day ?? 0, ParseTime(slot?.Start) ?? -1, ParseTime(slot?.End) ?? -1)).ToArray();
        if (!slots.All(RecurringTrainingRules.IsValidSlot))
        {
            return InvalidSlots("Choose a valid day and an end time after the start within that day.");
        }

        if (RecurringTrainingRules.HasOverlaps(slots))
        {
            return InvalidSlots("Training slots on the same day cannot overlap.");
        }

        var schedule = await store.ReplaceScheduleAsync(id, slots, cancellationToken);
        return schedule is null ? Results.NotFound() : Results.Ok(ToResponse(schedule));
    }

    private static IResult InvalidSlots(string message) => Results.ValidationProblem(
        new Dictionary<string, string[]>(StringComparer.Ordinal) { ["slots"] = [message] });

    private static ScheduleResponse ToResponse(RecurringTrainingSchedule schedule) =>
        new(schedule.Slots.Select(slot => new SlotInput(slot.Day, FormatTime(slot.Start), FormatTime(slot.End))).ToArray(),
            schedule.Frequency, schedule.TotalMinutes, schedule.Classification);

    private static int? ParseTime(string? value)
    {
        if (value == "24:00")
        {
            return RecurringTrainingRules.MinutesPerDay;
        }

        return TimeOnly.TryParseExact(value, ClockFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time.Hour * 60 + time.Minute
            : null;
    }

    private static string FormatTime(int minute) => minute == RecurringTrainingRules.MinutesPerDay
        ? "24:00"
        : new TimeOnly(minute / 60, minute % 60).ToString(ClockFormat, CultureInfo.InvariantCulture);

    private sealed record StatusInput(string? Status);
    private sealed record SuspensionInput(DateOnly? StartDate, DateOnly? ReturnDate, string? Reason);
    private sealed record SlotInput(int Day, string? Start, string? End);
    private sealed record ScheduleInput(IReadOnlyList<SlotInput?>? Slots);
    private sealed record ScheduleResponse(IReadOnlyList<SlotInput> Slots, int Frequency, int TotalMinutes, string Classification);

    private sealed record DirectoryParameters(
        string? Q,
        string? Status,
        string? Age,
        string? DocumentType,
        DateOnly? EnrolledFrom,
        DateOnly? EnrolledTo,
        string? Sort,
        int? Page,
        int? PageSize,
        string? Schedule,
        [FromQuery] int[]? Days,
        string? TrainingFrom,
        string? TrainingTo)
    {
        internal MemberDirectoryQuery ToQuery() => new(
            Q?.Trim(), Status, Age, DocumentType?.Trim().ToUpperInvariant(), EnrolledFrom, EnrolledTo,
            Sort ?? "name", Page ?? 1, PageSize ?? DirectoryDefaultPageSize, Schedule, Days ?? [],
            ParseTime(TrainingFrom), ParseTime(TrainingTo));
    }
}
