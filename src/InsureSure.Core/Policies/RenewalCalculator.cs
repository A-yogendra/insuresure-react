namespace InsureSure.Core.Policies;

public record RenewalTerms(DateOnly StartDate, DateOnly EndDate, DateOnly FirstInceptionDate, bool IsContinuous, bool IsEarly);

/// <summary>Section 6 step 7 – dates of a renewed policy-year row. Pure C#.</summary>
public static class RenewalCalculator
{
    public static DateOnly EndFor(DateOnly start) => start.AddYears(1).AddDays(-1);

    /// <param name="oldEndDate">EndDate of the policy being renewed.</param>
    /// <param name="oldFirstInception">FirstInceptionDate of the policy being renewed.</param>
    /// <param name="renewalDate">The date the customer renews (today).</param>
    /// <param name="graceDays">RuleSettings.RenewalGraceDays.</param>
    public static RenewalTerms Compute(DateOnly oldEndDate, DateOnly oldFirstInception, DateOnly renewalDate, int graceDays)
    {
        if (renewalDate <= oldEndDate)
        {
            // Early renewal: the new year starts the day after the old one ends, so rows never overlap.
            var start = oldEndDate.AddDays(1);
            return new RenewalTerms(start, EndFor(start), oldFirstInception, IsContinuous: true, IsEarly: true);
        }

        var withinGrace = renewalDate <= oldEndDate.AddDays(graceDays);
        return withinGrace
            ? new RenewalTerms(renewalDate, EndFor(renewalDate), oldFirstInception, IsContinuous: true, IsEarly: false)
            : new RenewalTerms(renewalDate, EndFor(renewalDate), renewalDate, IsContinuous: false, IsEarly: false);
    }

    /// <summary>JoinedDate for a member cloned onto the renewed row.</summary>
    public static DateOnly ClonedJoinedDate(DateOnly oldJoinedDate, RenewalTerms terms) =>
        terms.IsContinuous ? oldJoinedDate : terms.StartDate;
}
