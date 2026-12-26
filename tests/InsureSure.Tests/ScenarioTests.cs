using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Core.Rules;
using InsureSure.Infrastructure.Seed;
using InsureSure.Tests.Support;
using Xunit.Abstractions;

namespace InsureSure.Tests;

/// <summary>One data-driven claim scenario: setup, the rule findings it must produce, and the resulting status.</summary>
public sealed record Scenario(
    int No,
    string Name,
    Func<ClaimScenario> Setup,
    string[] ExpectedIssues,
    ClaimStatus ExpectedStatus,
    Action<ClaimAssessment>? Verify = null)
{
    public override string ToString() => $"{No:00} {Name}";
}

/// <summary>Section 11, Scenarios 2–40 (Scenario 1 – Ravi – is in <see cref="RaviScenarioTests"/> and is also scenario 1 here).</summary>
public static class Scenarios
{
    private static readonly DateTime T = ClaimScenario.Today.Date;
    private static DateOnly D(DateTime d) => DateOnly.FromDateTime(d);

    private const string Missing = RuleNames.DocumentsMissingPrefix;
    private const string Poor = RuleNames.DocumentsQualityPrefix;

    public static readonly IReadOnlyList<Scenario> All = new List<Scenario>
    {
        new(1, "Ravi first assessment: missing bill, blurry discharge summary, receipts mismatch",
            () => new ClaimScenario().WithoutDocument(ReferenceData.DocFinalBill).WithPoorDocument(ReferenceData.DocDischargeSummary)
                .Also(s => s.Claim.EnteredReceiptsTotal = 140000m),
            new[] { Missing, Poor, RuleNames.ReceiptsTotal }, ClaimStatus.ActionRequired,
            a => { Assert.Equal(55, a.Score.Score); Assert.Equal(ScoreBand.Medium, a.Score.Band); Assert.Equal(91125m, a.Payout.EstimatedPayable); }),

        new(2, "Claim against a PendingPayment policy is blocked",
            () => new ClaimScenario().CreatePolicyChain(D(T.AddDays(-60)), 1, PolicyStatus.PendingPayment),
            new[] { RuleNames.PolicyCover }, ClaimStatus.NotEligible,
            a => { Assert.Equal(0, a.Score.Score); Assert.Equal(ScoreBand.NotEligible, a.Score.Band); Assert.Equal(0m, a.Payout.EstimatedPayable); }),

        new(3, "Claim against a Lapsed policy is blocked",
            () => new ClaimScenario().CreatePolicyChain(D(T.AddDays(-60)), 1, PolicyStatus.Lapsed),
            new[] { RuleNames.PolicyCover }, ClaimStatus.NotEligible),

        new(4, "Claim against last year's Expired row still resolves (late submission only → Ready)",
            () => new ClaimScenario().UseRow(1).WithStay(new DateTime(2025, 6, 10, 9, 0, 0), new DateTime(2025, 6, 13, 12, 0, 0)),
            new[] { RuleNames.LateSubmission }, ClaimStatus.Ready,
            a => Assert.Equal(PolicyStatus.Expired, a.Verification.CoveringPolicy!.Status)),

        new(5, "Patient is not a member of the covering policy",
            () => new ClaimScenario().Also(s => s.Claim.MemberId = 987654),
            new[] { RuleNames.PolicyMember }, ClaimStatus.NotEligible),

        new(6, "Remaining sum insured = 0 → Sum insured exhausted",
            () => new ClaimScenario().WithApproved(500000m),
            new[] { RuleNames.PolicySumInsured }, ClaimStatus.NotEligible),

        new(7, "Illness inside the 30-day initial waiting period",
            () => new ClaimScenario().CreatePolicyChain(D(T.AddDays(-20)), 1),
            new[] { RuleNames.InitialWaiting }, ClaimStatus.NotEligible),

        new(8, "Accident inside the initial 30 days passes",
            () => new ClaimScenario().CreatePolicyChain(D(T.AddDays(-20)), 1).WithType(ClaimType.Accident).WithDisease(ClaimScenario.Fracture),
            Array.Empty<string>(), ClaimStatus.Ready),

        new(9, "Priya: cataract two months after inception → specific waiting period",
            () => new ClaimScenario().CreatePolicyChain(D(T.AddMonths(-2)), 1).WithDisease(ClaimScenario.Cataract),
            new[] { RuleNames.SpecificWaiting }, ClaimStatus.NotEligible),

        new(10, "Plan-specific waiting (12 months) overrides the default 24 months",
            () => new ClaimScenario().CreatePolicyChain(D(T.AddMonths(-14)), 2).WithDisease(ClaimScenario.Cataract)
                .Also(s => s.PlanDiseaseRule = new PlanDiseaseRule { PlanId = s.Plan.PlanId, DiseaseId = ClaimScenario.Cataract.DiseaseId, WaitingMonths = 12 }),
            Array.Empty<string>(), ClaimStatus.Ready),

        new(11, "Suresh: diabetes declared a year ago → 36-month pre-existing disease waiting",
            () => new ClaimScenario().WithPlan(Plan(ReferenceData.BasicCare), 500000m).CreatePolicyChain(D(T.AddYears(-1).AddDays(20)), 1)
                .WithDeclaredCondition(ClaimScenario.Diabetes).WithDisease(ClaimScenario.Diabetes),
            new[] { RuleNames.PedWaiting }, ClaimStatus.NotEligible),

        new(12, "Pre-existing disease claim within 12 months after its waiting ended → −5, NeedsReview, still Ready",
            () => new ClaimScenario().CreatePolicyChain(D(T.AddMonths(-42)), 4).WithDeclaredCondition(ClaimScenario.Diabetes).WithDisease(ClaimScenario.Diabetes),
            new[] { RuleNames.PedRecentClaim }, ClaimStatus.Ready,
            a => { Assert.Equal(EligibilityResult.NeedsReview, a.Score.Eligibility); Assert.Equal(95, a.Score.Score); }),

        new(13, "Permanently excluded diagnosis",
            () => new ClaimScenario().WithDisease(ClaimScenario.Cosmetic)
                .Also(s => s.Exclusion = new PermanentExclusion { DiseaseId = ClaimScenario.Cosmetic.DiseaseId, Description = "Cosmetic or aesthetic treatment" }),
            new[] { RuleNames.PermanentExclusion }, ClaimStatus.NotEligible),

        new(14, "Stay under 24 hours for a non-day-care illness",
            () => new ClaimScenario().WithStay(T.AddDays(-3).AddHours(8), T.AddDays(-3).AddHours(18)).ClearLines()
                .AddLine("Doctor/Surgeon Fees", 10000m, D(T.AddDays(-3))).AddLine("Pharmacy", 5000m, D(T.AddDays(-3))).WithConsistentTotals(),
            new[] { RuleNames.MinimumStay }, ClaimStatus.NotEligible),

        new(15, "Day-care procedure under 24 hours passes",
            () => DayCareCataract(),
            Array.Empty<string>(), ClaimStatus.Ready),

        new(16, "Discharge before admission",
            () => new ClaimScenario().WithStay(T.AddDays(-3).AddHours(10), T.AddDays(-4).AddHours(10)).ClearLines()
                .AddLine("Pharmacy", 10000m, D(T.AddDays(-3))).WithConsistentTotals(),
            new[] { RuleNames.DatesValid, RuleNames.BillDates }, ClaimStatus.NotEligible),

        new(17, "Accident claim with a non-injury diagnosis → −15 (fixable)",
            () => new ClaimScenario().WithType(ClaimType.Accident).WithDisease(ClaimScenario.Dengue),
            new[] { RuleNames.AccidentDiagnosis }, ClaimStatus.ActionRequired,
            a => Assert.Equal(85, a.Score.Score)),

        new(18, "High band (80) with one missing mandatory document → ActionRequired",
            () => new ClaimScenario().WithoutDocument(ReferenceData.DocIdProof),
            new[] { Missing }, ClaimStatus.ActionRequired,
            a => { Assert.Equal(80, a.Score.Score); Assert.Equal(ScoreBand.High, a.Score.Band); }),

        new(19, "Accident claim without the FIR / medico-legal certificate",
            () => new ClaimScenario().WithType(ClaimType.Accident).WithDisease(ClaimScenario.Fracture).WithoutDocument(ReferenceData.DocFir),
            new[] { Missing }, ClaimStatus.ActionRequired),

        new(20, "Poor-quality document → −10",
            () => new ClaimScenario().WithPoorDocument(ReferenceData.DocReceipts),
            new[] { Poor }, ClaimStatus.ActionRequired,
            a => Assert.Equal(90, a.Score.Score)),

        new(21, "Bill line items do not add up to the final bill",
            () => new ClaimScenario().Also(s => { s.Claim.EnteredBillTotal = 160000m; s.Claim.EnteredReceiptsTotal = 160000m; }),
            new[] { RuleNames.LineItemsTotal }, ClaimStatus.ActionRequired),

        new(22, "Receipts total ≠ final bill total",
            () => new ClaimScenario().Also(s => s.Claim.EnteredReceiptsTotal = 120000m),
            new[] { RuleNames.ReceiptsTotal }, ClaimStatus.ActionRequired),

        new(23, "Claimed amount exceeds the final bill",
            () => new ClaimScenario().Also(s => s.Claim.ClaimedAmount = 165000m),
            new[] { RuleNames.ClaimedAmount }, ClaimStatus.ActionRequired),

        new(24, "Bill line dated before admission",
            () => new ClaimScenario().AddLine("Other", 2000m, D(T.AddDays(-12))).WithConsistentTotals(),
            new[] { RuleNames.BillDates }, ClaimStatus.ActionRequired),

        new(25, "Room line where days × rate ≠ billed amount",
            () => new ClaimScenario().Also(s => s.Claim.BillItems.First().BilledAmount = 25000m).WithConsistentTotals(),
            new[] { RuleNames.RoomAmounts }, ClaimStatus.ActionRequired),

        new(26, "Room + ICU days exceed the stay length",
            () => new ClaimScenario().Also(s => { var r = s.Claim.BillItems.First(); r.Days = 5; r.BilledAmount = 40000m; }).WithConsistentTotals(),
            new[] { RuleNames.RoomDaysWithinStay }, ClaimStatus.ActionRequired),

        new(27, "Late submission only → Ready (non-fixable soft flag)",
            () => new ClaimScenario().WithStay(T.AddDays(-45).AddHours(9), T.AddDays(-42).AddHours(11)),
            new[] { RuleNames.LateSubmission }, ClaimStatus.Ready,
            a => { Assert.Equal(90, a.Score.Score); Assert.Equal(ScoreBand.High, a.Score.Band); }),

        new(28, "Disease sub-limit caps the payout",
            () => DayCareCataract().Also(s => s.PlanDiseaseRule = new PlanDiseaseRule { PlanId = s.Plan.PlanId, DiseaseId = ClaimScenario.Cataract.DiseaseId, SubLimitAmount = 30000m }),
            new[] { RuleNames.PayoutSubLimit }, ClaimStatus.Ready,
            a => { Assert.Equal(10000m, a.Payout.SubLimitDeduction); Assert.Equal(27000m, a.Payout.EstimatedPayable); Assert.Equal(13000m, a.Payout.CustomerPays); }),

        new(29, "Deductible (Senior Secure ₹10,000) then 20% co-pay",
            () => new ClaimScenario().WithPlan(Plan(ReferenceData.SeniorSecure), 500000m).ClearLines()
                .AddLine("Pharmacy", 50000m, D(T.AddDays(-6))).AddLine("Investigations", 10000m, D(T.AddDays(-6))).WithConsistentTotals(),
            new[] { RuleNames.PayoutDeductible }, ClaimStatus.Ready,
            a => { Assert.Equal(10000m, a.Payout.DeductibleApplied); Assert.Equal(10000m, a.Payout.CoPayAmount); Assert.Equal(40000m, a.Payout.EstimatedPayable); }),

        new(30, "Payout capped at the remaining sum insured → −10 (non-fixable)",
            () => new ClaimScenario().WithApproved(480000m),
            new[] { RuleNames.PayoutSiCap }, ClaimStatus.Ready,
            a => { Assert.Equal(20000m, a.Payout.EstimatedPayable); Assert.Equal(130000m, a.Payout.CustomerPays); Assert.Equal(90, a.Score.Score); }),

        new(31, "Score clamped at 0 (all eight documents missing)",
            () => new ClaimScenario().Also(s => s.Documents.Clear()),
            Enumerable.Repeat(Missing, 8).ToArray(), ClaimStatus.ActionRequired,
            a => { Assert.Equal(0, a.Score.Score); Assert.Equal(ScoreBand.Low, a.Score.Band); }),

        new(32, "Score clamped at 95 for a clean claim",
            () => new ClaimScenario(),
            Array.Empty<string>(), ClaimStatus.Ready,
            a => { Assert.Equal(95, a.Score.Score); Assert.Equal(ScoreBand.High, a.Score.Band); }),

        new(33, "Six continuous years → moratorium Info",
            () => new ClaimScenario().CreatePolicyChain(D(T.AddYears(-6).AddDays(30)), 6),
            new[] { RuleNames.Moratorium }, ClaimStatus.Ready),

        new(34, "Member added at renewal: specific waiting counted from JoinedDate, not FirstInceptionDate",
            () => new ClaimScenario().Also(s => s.WithJoinedDate(s.CurrentPolicy.StartDate)).WithDisease(ClaimScenario.Cataract),
            new[] { RuleNames.SpecificWaiting }, ClaimStatus.NotEligible),

        new(35, "Member added at renewal: initial waiting counted from JoinedDate",
            () => new ClaimScenario().WithJoinedDate(D(T.AddDays(-15))),
            new[] { RuleNames.InitialWaiting }, ClaimStatus.NotEligible),

        new(36, "Renewal after the grace period reset FirstInceptionDate → specific waiting restarts",
            () => new ClaimScenario().Also(s => { s.WithFirstInception(s.CurrentPolicy.StartDate); s.WithJoinedDate(s.CurrentPolicy.StartDate); })
                .WithDisease(ClaimScenario.KneeOa),
            new[] { RuleNames.SpecificWaiting }, ClaimStatus.NotEligible),

        new(37, "Listed non-payable item on a pharmacy line pays nothing",
            () => new ClaimScenario().Also(s => s.Claim.BillItems.Single(b => b.Category!.Name == "Pharmacy").NonPayableItemId = 1),
            Array.Empty<string>(), ClaimStatus.Ready,
            a => { Assert.Equal(71250m, a.Payout.LineSubtotal); Assert.Contains(a.Payout.Lines, l => l.Billed == 30000m && l.Payable == 0m && l.Reason == "Non-payable item"); }),

        new(38, "ICU cap (2% of SI) and no ward row → proportionate ratio 1",
            () => new ClaimScenario().ClearLines().AddLine("ICU Charges", 30000m, D(T.AddDays(-6)), days: 2, rate: 15000m)
                .AddLine("Doctor/Surgeon Fees", 20000m, D(T.AddDays(-5))).WithConsistentTotals(),
            Array.Empty<string>(), ClaimStatus.Ready,
            a => { Assert.Equal(10000m, a.Payout.IcuCap); Assert.Equal(1m, a.Payout.ProportionateRatio); Assert.Equal(40000m, a.Payout.LineSubtotal); Assert.Null(a.Payout.RoomTip); }),

        new(39, "Approved claims on last year's row do not reduce this year's sum insured",
            () => new ClaimScenario().Also(s => s.ApprovedTotals[s.Policies[1].PolicyId] = 500000m),
            Array.Empty<string>(), ClaimStatus.Ready,
            a => { Assert.Equal(500000m, a.Verification.RemainingSumInsured); Assert.Equal(91125m, a.Payout.EstimatedPayable); }),

        new(40, "Anita: current year used up by approved claims (₹3L Basic Care)",
            () => new ClaimScenario().WithPlan(Plan(ReferenceData.BasicCare), 300000m).CreatePolicyChain(D(T.AddMonths(-18)), 2)
                .Also(s => s.WithApproved(180000m).WithApproved(120000m)).WithDisease(ClaimScenario.Dengue),
            new[] { RuleNames.PolicySumInsured }, ClaimStatus.NotEligible),
    };

    private static InsurancePlan Plan(string name) => ReferenceData.Plans().Single(p => p.PlanName == name);

    private static ClaimScenario DayCareCataract() => new ClaimScenario().WithDisease(ClaimScenario.Cataract).WithType(ClaimType.DayCare)
        .WithStay(T.AddDays(-3).AddHours(8), T.AddDays(-3).AddHours(15)).ClearLines()
        .AddLine("OT Charges", 20000m, D(T.AddDays(-3))).AddLine("Doctor/Surgeon Fees", 15000m, D(T.AddDays(-3)))
        .AddLine("Pharmacy", 5000m, D(T.AddDays(-3))).WithConsistentTotals();

    public static IEnumerable<object[]> Data => All.Select(s => new object[] { s });

    /// <summary>A rule finding "detects" an expected issue when its name matches (exactly or by prefix) and it fired (failed, or Info).</summary>
    public static List<RuleResult> Findings(ClaimAssessment a) =>
        a.Results.Where(r => !r.Passed || (r.Severity == RuleSeverity.Info && IsReportableInfo(r.RuleName))).ToList();

    private static bool IsReportableInfo(string rule) => rule is RuleNames.Moratorium or RuleNames.PayoutSubLimit or RuleNames.PayoutDeductible;

    public static bool Matches(string expected, string rule) => rule == expected || rule.StartsWith(expected + ":", StringComparison.Ordinal);

    /// <summary>Counts how many expected issues were found (each finding can satisfy one expectation).</summary>
    public static int CountDetected(IEnumerable<string> expected, IReadOnlyList<RuleResult> findings)
    {
        var pool = findings.Select(f => f.RuleName).ToList();
        var detected = 0;
        foreach (var e in expected)
        {
            var i = pool.FindIndex(r => Matches(e, r));
            if (i < 0) continue;
            detected++;
            pool.RemoveAt(i);
        }
        return detected;
    }
}

public class ScenarioTests
{
    private readonly ITestOutputHelper _output;
    public ScenarioTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void There_are_forty_scenarios() => Assert.Equal(40, Scenarios.All.Select(s => s.No).Distinct().Count());

    [Theory]
    [MemberData(nameof(Scenarios.Data), MemberType = typeof(Scenarios))]
    public void Scenario_produces_expected_findings_and_status(Scenario scenario)
    {
        var a = scenario.Setup().Assess();
        var findings = Scenarios.Findings(a);

        // Every expected issue is found …
        Assert.Equal(scenario.ExpectedIssues.Length, Scenarios.CountDetected(scenario.ExpectedIssues, findings));
        // … and nothing else is flagged (score-affecting or blocking).
        var unexpected = findings.Where(f => f.Severity != RuleSeverity.Info && !scenario.ExpectedIssues.Any(e => Scenarios.Matches(e, f.RuleName))).ToList();
        Assert.True(unexpected.Count == 0, "Unexpected findings: " + string.Join("; ", unexpected.Select(u => $"{u.RuleName}: {u.Message}")));

        Assert.Equal(scenario.ExpectedStatus, a.Status);
        if (a.Status == ClaimStatus.NotEligible)
        {
            Assert.Equal(0, a.Score.Score);
            Assert.Equal(ScoreBand.NotEligible, a.Score.Band);
            Assert.Equal(EligibilityResult.NotEligible, a.Score.Eligibility);
        }
        Assert.InRange(a.Score.Score, 0, 95);
        scenario.Verify?.Invoke(a);
    }

    /// <summary>Detection rate = expected issues found ÷ expected issues. Target ≥ 80%.</summary>
    [Fact]
    public void Detection_rate_report()
    {
        var lines = new List<string> { "InsureSure rule-engine detection report", new string('=', 96), $"{"#",-3} {"Scenario",-80} {"Found",5}/{"Exp",-3}" };
        int expected = 0, found = 0;
        foreach (var s in Scenarios.All)
        {
            var findings = Scenarios.Findings(s.Setup().Assess());
            var hit = Scenarios.CountDetected(s.ExpectedIssues, findings);
            expected += s.ExpectedIssues.Length;
            found += hit;
            var name = s.Name.Length > 80 ? s.Name[..77] + "..." : s.Name;
            lines.Add($"{s.No,-3} {name,-80} {hit,5}/{s.ExpectedIssues.Length,-3}");
        }
        var rate = expected == 0 ? 1m : (decimal)found / expected;
        lines.Add(new string('-', 96));
        lines.Add($"Detection rate: {found}/{expected} = {rate:P1} (target ≥ 80%)");

        foreach (var l in lines) _output.WriteLine(l);
        var path = Path.Combine(AppContext.BaseDirectory, "detection-rate.txt");
        File.WriteAllLines(path, lines);
        Console.WriteLine(string.Join(Environment.NewLine, lines));

        Assert.True(rate >= 0.8m, $"Detection rate {rate:P1} is below 80%.");
    }
}
