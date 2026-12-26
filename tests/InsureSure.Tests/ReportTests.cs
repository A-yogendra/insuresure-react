using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Core.Reports;
using InsureSure.Infrastructure.Reports;
using InsureSure.Infrastructure.Seed;
using InsureSure.Tests.Support;

namespace InsureSure.Tests;

/// <summary>Milestone 7 – readiness report model and QuestPDF export.</summary>
public class ReportTests
{
    static ReportTests() => QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

    /// <summary>Applies an assessment to the in-memory claim the same way ClaimReadinessService persists it.</summary>
    private static Claim Persisted(ClaimScenario s)
    {
        var a = s.Assess();
        var c = s.Claim;
        c.ClaimNumber = "CLM-20261225-RAVI01";
        c.Policy!.PolicyNumber = "POL-20260124-RAVI03";
        c.Hospital = new Hospital { Name = "Charminar Multispeciality Hospital", City = "Hyderabad" };
        c.Disease = s.Disease;
        foreach (var d in s.Documents) c.Documents.Add(d);
        var id = 1;
        foreach (var r in a.Results)
            c.RuleResults.Add(new RuleEvaluationResult { ResultId = id++, RuleName = r.RuleName, Passed = r.Passed, Severity = r.Severity, ScoreImpact = r.ScoreImpact, Message = r.Message });
        foreach (var l in a.Payout.Lines)
        {
            var item = c.BillItems.Single(b => b.BillItemId == l.Key);
            item.PayableAmount = l.Payable;
            item.DeductedAmount = l.Deducted;
            item.DeductionReason = l.Reason;
        }
        c.EligibilityResult = a.Score.Eligibility;
        c.LikelihoodScore = a.Score.Score;
        c.ScoreBand = a.Score.Band;
        c.EstimatedPayable = a.Payout.EstimatedPayable;
        c.CustomerPays = a.Payout.CustomerPays;
        c.Status = a.Status;
        c.LastAssessedOn = ClaimScenario.Today;
        return c;
    }

    private static ReadinessReport RaviFirstReport() => ReadinessReport.From(
        Persisted(new ClaimScenario().WithoutDocument(ReferenceData.DocFinalBill).WithPoorDocument(ReferenceData.DocDischargeSummary)
            .Also(s => s.Claim.EnteredReceiptsTotal = 140000m)),
        ClaimScenario.Checklist);

    [Fact]
    public void Report_contains_score_payout_actions_and_room_tip()
    {
        var r = RaviFirstReport();
        Assert.Equal(55, r.Score);
        Assert.Equal(ScoreBand.Medium, r.Band);
        Assert.Equal(ClaimStatus.ActionRequired, r.Status);
        Assert.Equal(91125m, r.InsurerPays);
        Assert.Equal(58875m, r.CustomerPays);
        Assert.Equal(150000m, r.LinesBilled);
        Assert.Equal(101250m, r.LinesPayable);
        Assert.Equal(3, r.ActionItems.Count);
        Assert.Contains(r.ActionItems, a => a.StartsWith("Upload: Final bill with breakup"));
        Assert.Contains(r.Documents, d => d.DocumentType == ReferenceData.DocFinalBill && !d.Uploaded);
        Assert.Contains(r.Documents, d => d.DocumentType == ReferenceData.DocDischargeSummary && d.Quality == QualityStatus.Poor);
        Assert.Contains("42,750", r.RoomTip);
        Assert.Contains("39,375", r.RoomTip);
        Assert.Contains(r.ClaimLevelSteps, s => s.Contains("10,125"));
        Assert.Contains(r.Rules, x => x.Mark == ReportMark.Warning && x.ScoreImpact == -20);
        Assert.Contains(r.Rules, x => x.Mark == ReportMark.Passed);
    }

    [Fact]
    public void Pdf_export_renders()
    {
        var pdf = new QuestPdfReportService().RenderPdf(RaviFirstReport());
        Assert.True(pdf.Length > 5000);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
        File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "ravi-readiness-report.pdf"), pdf);
    }

    [Fact]
    public void Blocked_claim_report_lists_the_block_as_an_action()
    {
        var r = ReadinessReport.From(Persisted(new ClaimScenario().WithApproved(500000m)), ClaimScenario.Checklist);
        Assert.Equal(0, r.Score);
        Assert.Equal(0m, r.InsurerPays);
        Assert.StartsWith("Not claimable: Sum insured exhausted", r.ActionItems[0]);
        Assert.Equal(ReportMark.Failed, r.Rules[0].Mark);
        Assert.Null(r.RoomTip);
    }
}
