using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;

namespace InsureSure.Core.Rules;

/// <summary>Sections 7.1 (policy verification) and 7.2 (eligibility rules). Pure C#.</summary>
public sealed class EligibilityService : IEligibilityService
{
    public EligibilityEvaluation Evaluate(ClaimAssessmentContext ctx)
    {
        var results = new List<RuleResult>();
        var claim = ctx.Claim;
        var s = ctx.Settings;
        var admissionDay = DateOnly.FromDateTime(claim.AdmissionDate);

        // ---------- 7.1 Policy verification ----------
        var covering = ctx.CustomerPolicies
            .Where(p => (p.Status == PolicyStatus.Active || p.Status == PolicyStatus.Expired) && p.StartDate <= admissionDay && admissionDay <= p.EndDate)
            .OrderByDescending(p => p.PolicyId == claim.PolicyId)
            .ThenByDescending(p => p.StartDate)
            .FirstOrDefault();

        bool memberCovered = false;
        decimal? remaining = null;
        if (covering == null)
        {
            results.Add(RuleResult.Block(RuleNames.PolicyCover,
                $"No active policy on admission date ({admissionDay:dd MMM yyyy}). Pending-payment and lapsed policies do not provide cover."));
        }
        else
        {
            results.Add(RuleResult.Pass(RuleNames.PolicyCover, RuleSeverity.Block,
                $"Policy {covering.PolicyNumber} ({covering.Status}) covers the admission date ({covering.StartDate:dd MMM yyyy} – {covering.EndDate:dd MMM yyyy})."));

            memberCovered = covering.Members.Any(m => m.MemberId == claim.MemberId);
            results.Add(memberCovered
                ? RuleResult.Pass(RuleNames.PolicyMember, RuleSeverity.Block, $"{ctx.Member.FullName} is a member of policy {covering.PolicyNumber}.")
                : RuleResult.Block(RuleNames.PolicyMember, $"{ctx.Member.FullName} is not a member of policy {covering.PolicyNumber}."));

            var approved = ctx.ApprovedTotalsByPolicy.TryGetValue(covering.PolicyId, out var a) ? a : 0m;
            remaining = Math.Max(0m, covering.SumInsured - approved);
            results.Add(remaining == 0m
                ? RuleResult.Block(RuleNames.PolicySumInsured, $"Sum insured exhausted: approved claims have used the full ₹{RoomTip.Money(covering.SumInsured)} for this policy year.")
                : RuleResult.Pass(RuleNames.PolicySumInsured, RuleSeverity.Block, $"Remaining sum insured ₹{RoomTip.Money(remaining.Value)} of ₹{RoomTip.Money(covering.SumInsured)}."));
        }

        // ---------- 7.2 Eligibility rules ----------
        // Date sanity first: every stay-based rule depends on it.
        var datesValid = claim.DischargeDate >= claim.AdmissionDate;
        results.Add(datesValid
            ? RuleResult.Pass(RuleNames.DatesValid, RuleSeverity.Block, "Discharge is on or after admission.")
            : RuleResult.Block(RuleNames.DatesValid, "Discharge date is before the admission date."));

        if (datesValid)
        {
            var hours = (claim.DischargeDate - claim.AdmissionDate).TotalHours;
            if (hours < 24 && !ctx.Disease.IsDayCare)
                results.Add(RuleResult.Block(RuleNames.MinimumStay,
                    $"Hospitalised for {hours:0.#} hours; at least 24 hours are required unless the treatment is a listed day-care procedure."));
            else
                results.Add(RuleResult.Pass(RuleNames.MinimumStay, RuleSeverity.Block,
                    hours < 24 ? $"Day-care procedure ({hours:0.#} hours) – the 24-hour minimum does not apply." : $"Stay of {hours:0.#} hours meets the 24-hour minimum."));
        }

        results.Add(ctx.Exclusion != null
            ? RuleResult.Block(RuleNames.PermanentExclusion, $"Permanently excluded: {ctx.Exclusion.Description}.")
            : RuleResult.Pass(RuleNames.PermanentExclusion, RuleSeverity.Block, $"{ctx.Disease.Name} is not a permanent exclusion."));

        // Waiting periods need the covering row (FirstInceptionDate); without it the claim is already blocked.
        if (covering != null)
        {
            var coverStart = Max(covering.FirstInceptionDate, ctx.Member.JoinedDate);

            // Initial waiting (not for accidents)
            if (claim.ClaimType == ClaimType.Accident)
            {
                results.Add(RuleResult.Pass(RuleNames.InitialWaiting, RuleSeverity.Block, "Initial waiting period does not apply to accidents."));
            }
            else
            {
                var initialEnd = coverStart.AddDays(ctx.Plan.InitialWaitingDays);
                results.Add(admissionDay < initialEnd
                    ? RuleResult.Block(RuleNames.InitialWaiting, $"Admitted within the {ctx.Plan.InitialWaitingDays}-day initial waiting period (cover started {coverStart:dd MMM yyyy}; ends {initialEnd:dd MMM yyyy}).")
                    : RuleResult.Pass(RuleNames.InitialWaiting, RuleSeverity.Block, $"Initial {ctx.Plan.InitialWaitingDays}-day waiting period completed on {initialEnd:dd MMM yyyy}."));
            }

            // Specific disease waiting
            if (ctx.Disease.IsSpecificWaitingDisease)
            {
                var months = ctx.PlanDiseaseRule?.WaitingMonths ?? ctx.Plan.DefaultSpecificWaitingMonths;
                var end = coverStart.AddMonths(months);
                results.Add(admissionDay < end
                    ? RuleResult.Block(RuleNames.SpecificWaiting, $"{ctx.Disease.Name} has a {months}-month specific waiting period, which ends on {end:dd MMM yyyy}.")
                    : RuleResult.Pass(RuleNames.SpecificWaiting, RuleSeverity.Block, $"{months}-month specific-disease waiting period completed on {end:dd MMM yyyy}."));
            }

            // Pre-existing disease waiting
            var isPed = ctx.Member.Conditions.Any(c => c.DiseaseId == ctx.Disease.DiseaseId);
            if (isPed)
            {
                var pedEnd = coverStart.AddMonths(ctx.Plan.PedWaitingMonths);
                if (admissionDay < pedEnd)
                {
                    results.Add(RuleResult.Block(RuleNames.PedWaiting,
                        $"{ctx.Disease.Name} was declared as pre-existing; its {ctx.Plan.PedWaitingMonths}-month waiting period ends on {pedEnd:dd MMM yyyy}."));
                }
                else
                {
                    results.Add(RuleResult.Pass(RuleNames.PedWaiting, RuleSeverity.Block,
                        $"Pre-existing disease waiting period ({ctx.Plan.PedWaitingMonths} months) completed on {pedEnd:dd MMM yyyy}."));
                    var reviewEnd = pedEnd.AddMonths(s.PedReviewWindowMonths);
                    if (admissionDay < reviewEnd)
                    {
                        results.Add(RuleResult.Warn(RuleNames.PedRecentClaim, s.PedRecentClaimPenalty,
                            $"Pre-existing disease claim within {s.PedReviewWindowMonths} months after its waiting period ended – the insurer may review it closely."));
                    }
                }
            }

            // Moratorium
            var continuousYears = FullYears(coverStart, admissionDay);
            if (continuousYears >= s.MoratoriumYears)
            {
                results.Add(RuleResult.Info(RuleNames.Moratorium,
                    $"Protected by {s.MoratoriumYears}-year moratorium; non-disclosure cannot be used to reject; officer may review only for fraud ({continuousYears} continuous years)."));
            }
        }

        // Accident diagnosis
        if (claim.ClaimType == ClaimType.Accident)
        {
            results.Add(ctx.Disease.IsAccidentCode
                ? RuleResult.Pass(RuleNames.AccidentDiagnosis, RuleSeverity.Warning, $"Accident claim with an injury code ({ctx.Disease.Icd10Code}).")
                : RuleResult.Warn(RuleNames.AccidentDiagnosis, s.AccidentCodePenalty,
                    $"Accident claim, but the diagnosis {ctx.Disease.Icd10Code} is not an injury code (S00–T88). Check the diagnosis or claim type."));
        }

        return new EligibilityEvaluation(results, new PolicyVerification(covering, memberCovered, remaining));
    }

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;

    internal static int FullYears(DateOnly from, DateOnly to)
    {
        var years = to.Year - from.Year;
        if (from.AddYears(years) > to) years--;
        return Math.Max(0, years);
    }
}
