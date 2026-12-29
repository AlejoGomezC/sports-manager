namespace Sports.Core.Finances;

/// <summary>Rules for club membership configuration and COP amounts.</summary>
public static class FinanceRules
{
    private const decimal MaximumAmount = 999999999999.99m;

    /// <summary>The athlete uses a standard membership plan.</summary>
    public const string StandardPlan = "plan";

    /// <summary>The athlete has an individually agreed membership rate.</summary>
    public const string CustomRate = "custom";

    /// <summary>The athlete has no configured financial membership.</summary>
    public const string Unconfigured = "unconfigured";

    /// <summary>Validates plan details and an initial rate.</summary>
    public static Dictionary<string, string[]> Validate(CreatePlanInput input)
    {
        var errors = ValidateDetails(input.Name, input.SuggestedSchedule);
        ValidateAmount(input.Amount, errors);
        if (input.EffectiveFrom is null)
        {
            errors["effectiveFrom"] = ["Enter an effective date."];
        }

        if (input.Id is null || input.Id == Guid.Empty)
        {
            errors["id"] = ["Enter a valid plan identifier."];
        }

        return errors;
    }

    /// <summary>Validates plan details and the edit version.</summary>
    public static Dictionary<string, string[]> Validate(PlanDetailsInput input)
    {
        var errors = ValidateDetails(input.Name, input.SuggestedSchedule);
        if (input.IsArchived is null)
        {
            errors["isArchived"] = ["Choose whether to archive the plan."];
        }

        if (input.Revision is null || input.Revision == Guid.Empty)
        {
            errors["revision"] = ["Reload the plan before editing it."];
        }

        return errors;
    }

    /// <summary>Validates a plan rate change and the impact confirmation.</summary>
    public static Dictionary<string, string[]> Validate(PlanRateInput input)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        ValidateAmount(input.Amount, errors);
        if (input.ExpectedAssignedAthleteCount is null or < 0)
        {
            errors["expectedAssignedAthleteCount"] = ["Review the assignment count before confirming the new rate."];
        }

        return errors;
    }

    /// <summary>Validates the mutually exclusive sources of an athlete's rate.</summary>
    public static Dictionary<string, string[]> Validate(MembershipInput input)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        switch (input.Kind)
        {
            case StandardPlan:
                if (input.PlanId is null || input.PlanId == Guid.Empty)
                {
                    errors["planId"] = ["Select a membership plan."];
                }
                break;
            case CustomRate:
                ValidateAmount(input.Amount, errors);
                break;
            case Unconfigured:
                break;
            default:
                errors["kind"] = ["Choose a standard plan, custom rate, or unconfigured membership."];
                break;
        }

        if (input.Kind != StandardPlan && input.PlanId.HasValue)
        {
            errors["planId"] = ["Only standard memberships can reference a plan."];
        }

        if (input.Kind != CustomRate && input.Amount.HasValue)
        {
            errors["amount"] = ["Only custom memberships specify an amount."];
        }

        return errors;
    }

    private static Dictionary<string, string[]> ValidateDetails(string? name, string? suggestedSchedule)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (name?.Trim() is not { Length: > 0 and <= 100 } || name.Contains('\0'))
        {
            errors["name"] = ["Enter a plan name of up to 100 characters."];
        }

        if (suggestedSchedule?.Trim().Length > 250 || suggestedSchedule?.Contains('\0') == true)
        {
            errors["suggestedSchedule"] = ["Enter suggested schedule details of up to 250 characters."];
        }

        return errors;
    }

    private static void ValidateAmount(decimal? amount, Dictionary<string, string[]> errors)
    {
        if (amount is not (> 0 and <= MaximumAmount) || decimal.Round(amount.Value, 2) != amount.Value)
        {
            errors["amount"] = ["Enter a COP amount between 0.01 and 999,999,999,999.99, with at most two decimal places."];
        }
    }
}
