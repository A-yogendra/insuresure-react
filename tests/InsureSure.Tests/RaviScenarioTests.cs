using InsureSure.Core.Enums;
using InsureSure.Core.Rules;
using InsureSure.Infrastructure.Seed;
using InsureSure.Tests.Support;

namespace InsureSure.Tests;

/// <summary>Section 11, Scenario 1 – must pass exactly.</summary>
public class RaviScenarioTests
{
    private static ClaimScenario FirstAssessment() => new ClaimScenario()
        .WithoutDocument(ReferenceData.DocFinalBill)          // itemised bill missing (−20)
        .WithPoorDocument(ReferenceData.DocDischargeSummary)  // blurry discharge summary (−10)
        .Also(s => s.Claim.EnteredReceiptsTotal = 140000m);  // receipts ≠ bill (−15)

    [Fact]
    public void Line_level_payables_match_the_specification()
    {
        var payout = new ClaimScenario().Assess().Payout;
        var lines = payout.Lines.ToList();
        Assert.Equal(new[] { 15000m, 25000m, 18750m, 12500m, 30000m, 0m }, lines.Select(l => l.Payable).ToArray());
        Assert.Equal(150000m, lines.Sum(l => l.Billed));
        Assert.Equal(101250m, payout.LineSubtotal);
        Assert.Equal(5000m, payout.WardCap);
        Assert.Equal(0.625m, payout.ProportionateRatio);
        Assert.Equal("Non-payable item", lines[5].Reason);
        Assert.Equal("Proportionate deduction (37.50%)", lines[1].Reason);
    }

    [Fact]
    public void Estimated_payable_and_customer_pays_are_exact()
    {
        var p = new ClaimScenario().Assess().Payout;
        Assert.Equal(10125m, p.CoPayAmount);
        Assert.Equal(91125m, p.EstimatedPayable);
        Assert.Equal(58875m, p.CustomerPays);
    }

    [Fact]
    public void Room_tip_matches_the_specification()
    {
        var tip = new ClaimScenario().Assess().Payout.RoomTip;
        Assert.NotNull(tip);
        Assert.Equal(42750m, tip!.AvoidedDeductions);
        Assert.Equal(39375m, tip.OutOfPocketSaving);
        Assert.Equal(141000m, tip.HypotheticalBillTotal);
        Assert.Equal(19500m, tip.HypotheticalCustomerPays);
        Assert.Equal("A ₹5,000/day room would have avoided ₹42,750 in room-rent and proportionate deductions, saving you ₹39,375 after co-pay.", tip.Message);
    }

    [Fact]
    public void First_assessment_scores_55_medium_action_required()
    {
        var a = FirstAssessment().Assess();
        var failed = a.Results.Where(r => !r.Passed && r.Severity == RuleSeverity.Warning).Select(r => (r.RuleName, r.ScoreImpact)).ToList();

        Assert.Equal(3, failed.Count);
        Assert.Contains(failed, f => f.RuleName.StartsWith(RuleNames.DocumentsMissingPrefix) && f.ScoreImpact == -20);
        Assert.Contains(failed, f => f.RuleName.StartsWith(RuleNames.DocumentsQualityPrefix) && f.ScoreImpact == -10);
        Assert.Contains(failed, f => f.RuleName == RuleNames.ReceiptsTotal && f.ScoreImpact == -15);

        Assert.Equal(55, a.Score.Score);
        Assert.Equal(ScoreBand.Medium, a.Score.Band);
        Assert.Equal(EligibilityResult.Eligible, a.Score.Eligibility);
        Assert.Equal(ClaimStatus.ActionRequired, a.Status);
        // The payout estimate does not depend on the document problems.
        Assert.Equal(91125m, a.Payout.EstimatedPayable);
    }

    [Fact]
    public void After_fixes_scores_95_high_ready()
    {
        var a = new ClaimScenario().Assess();
        Assert.DoesNotContain(a.Results, r => !r.Passed && r.Severity != RuleSeverity.Info);
        Assert.Equal(95, a.Score.Score);
        Assert.Equal(ScoreBand.High, a.Score.Band);
        Assert.Equal(ClaimStatus.Ready, a.Status);
        Assert.Equal(91125m, a.Payout.EstimatedPayable);
        Assert.Equal(58875m, a.Payout.CustomerPays);
    }

    [Fact]
    public void Claim_level_deductions_are_stored_as_info_results()
    {
        var a = new ClaimScenario().Assess();
        Assert.Contains(a.Results, r => r.RuleName == RuleNames.PayoutSubtotal && r.Severity == RuleSeverity.Info && r.Message.Contains("1,01,250"));
        Assert.Contains(a.Results, r => r.RuleName == RuleNames.PayoutCoPay && r.Message.Contains("10,125"));
        Assert.Contains(a.Results, r => r.RuleName == RuleNames.RoomTip);
        Assert.All(a.Results.Where(r => r.Passed || r.Severity == RuleSeverity.Info), r => Assert.Equal(0, r.ScoreImpact));
    }
}

internal static class ScenarioExtensions
{
    public static ClaimScenario Also(this ClaimScenario s, Action<ClaimScenario> action)
    {
        action(s);
        return s;
    }
}
