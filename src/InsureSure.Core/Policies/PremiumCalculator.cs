using InsureSure.Core.Entities;
using InsureSure.Core.Enums;

namespace InsureSure.Core.Policies;

public record QuoteMember(string FullName, DateOnly DateOfBirth, Relationship Relationship);

public record PremiumQuote(
    decimal AnnualPremium,
    decimal BaseRate,
    int RatedAge,
    int AdultCount,
    int ChildCount,
    int ExtraAdults,
    decimal LoadFactor,
    IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
}

/// <summary>Section 6 – member validation and premium quote. Pure C#.</summary>
public static class PremiumCalculator
{
    public static bool IsAdultRelationship(Relationship r) =>
        r is Relationship.Self or Relationship.Spouse or Relationship.Father or Relationship.Mother;

    public static bool IsChildRelationship(Relationship r) => r is Relationship.Son or Relationship.Daughter;

    public static int AgeOn(DateOnly dob, DateOnly onDate)
    {
        var age = onDate.Year - dob.Year;
        if (dob > onDate.AddYears(-age)) age--;
        return age;
    }

    /// <summary>Validates the member list against the plan's rules. Returns a list of error messages.</summary>
    public static List<string> ValidateMembers(InsurancePlan plan, IReadOnlyList<QuoteMember> members, DateOnly onDate,
        int floaterMaxAdults, int floaterMaxChildren, bool checkEntryAge = true)
    {
        var errors = new List<string>();
        if (members.Count == 0)
        {
            errors.Add("Add at least one member.");
            return errors;
        }

        foreach (var m in members)
        {
            var age = AgeOn(m.DateOfBirth, onDate);
            if (m.DateOfBirth > onDate) errors.Add($"{m.FullName}: date of birth is in the future.");
            else if (checkEntryAge && (age < plan.MinEntryAge || age > plan.MaxEntryAge))
                errors.Add($"{m.FullName} is {age}; {plan.PlanName} accepts entry ages {plan.MinEntryAge}–{plan.MaxEntryAge}.");
        }

        if (members.Count(m => m.Relationship == Relationship.Self) > 1) errors.Add("Only one member can be 'Self'.");
        if (members.Count(m => m.Relationship == Relationship.Spouse) > 1) errors.Add("Only one member can be 'Spouse'.");

        if (plan.PlanType == PlanType.Individual)
        {
            if (members.Count != 1 || members[0].Relationship != Relationship.Self)
                errors.Add("An individual plan covers exactly one member: Self.");
        }
        else
        {
            var adults = members.Count(m => IsAdultRelationship(m.Relationship));
            var children = members.Count(m => IsChildRelationship(m.Relationship));
            if (adults > floaterMaxAdults) errors.Add($"A floater plan covers at most {floaterMaxAdults} adults.");
            if (children > floaterMaxChildren) errors.Add($"A floater plan covers at most {floaterMaxChildren} children.");
            if (!members.Any(m => AgeOn(m.DateOfBirth, onDate) >= 18))
                errors.Add("A floater policy must include at least one adult aged 18 or over.");
        }

        return errors;
    }

    /// <summary>
    /// Individual: rate(member's age band, SI).
    /// Floater: rate(eldest member's age band, SI) × (1 + adultLoad% × extraAdults + childLoad% × childCount), rounded to the rupee.
    /// </summary>
    public static PremiumQuote Quote(InsurancePlan plan, IReadOnlyList<PlanPremiumRate> rates, decimal sumInsured,
        IReadOnlyList<QuoteMember> members, DateOnly onDate, int floaterMaxAdults, int floaterMaxChildren, bool checkEntryAge = true)
    {
        var errors = ValidateMembers(plan, members, onDate, floaterMaxAdults, floaterMaxChildren, checkEntryAge);
        if (errors.Count > 0) return new PremiumQuote(0, 0, 0, 0, 0, 0, 0, errors);

        var ratedAge = members.Max(m => AgeOn(m.DateOfBirth, onDate));
        var rate = rates.FirstOrDefault(r => r.PlanId == plan.PlanId && r.SumInsured == sumInsured && r.AgeFrom <= ratedAge && ratedAge <= r.AgeTo);
        if (rate == null)
        {
            return new PremiumQuote(0, 0, ratedAge, 0, 0, 0, 0,
                new[] { $"No premium rate is configured for age {ratedAge} and sum insured {sumInsured:N0}." });
        }

        if (plan.PlanType == PlanType.Individual)
        {
            return new PremiumQuote(decimal.Round(rate.AnnualPremium, 0, MidpointRounding.AwayFromZero), rate.AnnualPremium, ratedAge, 1, 0, 0, 1m, Array.Empty<string>());
        }

        var adultCount = members.Count(m => IsAdultRelationship(m.Relationship));
        var childCount = members.Count(m => IsChildRelationship(m.Relationship));
        var extraAdults = Math.Max(0, adultCount - 1);
        var load = 1m + plan.FloaterAdultLoadPercent / 100m * extraAdults + plan.FloaterChildLoadPercent / 100m * childCount;
        var premium = decimal.Round(rate.AnnualPremium * load, 0, MidpointRounding.AwayFromZero);
        return new PremiumQuote(premium, rate.AnnualPremium, ratedAge, adultCount, childCount, extraAdults, load, Array.Empty<string>());
    }
}
