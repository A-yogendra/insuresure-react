using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Rules;

namespace InsureSure.Core.Reports;

public enum ReportMark { Passed, Failed, Warning, Info }

public sealed record ReportRule(ReportMark Mark, string RuleName, string Message, int ScoreImpact);
public sealed record ReportDocument(string DocumentType, string Requirement, bool Uploaded, string? FileName, QualityStatus? Quality, string? Remarks);
public sealed record ReportLine(string Category, string Description, decimal Billed, decimal Payable, decimal Deducted, string? Reason);

/// <summary>Section 9 – everything the screen view and the QuestPDF export show, built from the saved assessment.</summary>
public sealed class ReadinessReport
{
    public const string Disclaimer = "Preliminary assessment only. Final decision rests with the insurer.";

    public required string ClaimNumber { get; init; }
    public required string PolicyNumber { get; init; }
    public required string PlanName { get; init; }
    public required string MemberName { get; init; }
    public required string Relationship { get; init; }
    public required string Hospital { get; init; }
    public required string Diagnosis { get; init; }
    public required ClaimType ClaimType { get; init; }
    public required DateTime AdmissionDate { get; init; }
    public required DateTime DischargeDate { get; init; }
    public required ClaimStatus Status { get; init; }
    public DateTime? AssessedOn { get; init; }

    public EligibilityResult? Eligibility { get; init; }
    public int? Score { get; init; }
    public ScoreBand? Band { get; init; }

    public required IReadOnlyList<ReportRule> Rules { get; init; }
    public required IReadOnlyList<ReportDocument> Documents { get; init; }
    public required IReadOnlyList<ReportLine> Lines { get; init; }
    /// <summary>Claim-level steps (subtotal, sub-limit, deductible, co-pay, SI cap, estimate) as stored Info results.</summary>
    public required IReadOnlyList<string> ClaimLevelSteps { get; init; }
    public required IReadOnlyList<string> ActionItems { get; init; }
    public string? RoomTip { get; init; }

    public decimal BillTotal { get; init; }
    public decimal LinesBilled => Lines.Sum(l => l.Billed);
    public decimal LinesPayable => Lines.Sum(l => l.Payable);
    public decimal LinesDeducted => Lines.Sum(l => l.Deducted);
    public decimal? InsurerPays { get; init; }
    public decimal? CustomerPays { get; init; }
    public decimal? ApprovedAmount { get; init; }

    public bool IsAssessed => AssessedOn.HasValue;

    /// <summary>
    /// Builds the report from a claim with Policy.Plan, Member, Hospital, Disease, BillItems.Category, Documents.DocumentType and RuleResults loaded.
    /// </summary>
    public static ReadinessReport From(Claim claim, IReadOnlyList<ClaimChecklistItem> checklist)
    {
        var results = claim.RuleResults.OrderBy(r => r.ResultId).ToList();

        var rules = results
            .Where(r => !r.RuleName.StartsWith("Payout.", StringComparison.Ordinal) || !r.Passed)
            .Select(r => new ReportRule(
                r.Severity == RuleSeverity.Info ? ReportMark.Info : r.Passed ? ReportMark.Passed : r.Severity == RuleSeverity.Block ? ReportMark.Failed : ReportMark.Warning,
                r.RuleName, r.Message, r.ScoreImpact))
            .OrderBy(r => r.Mark switch { ReportMark.Failed => 0, ReportMark.Warning => 1, ReportMark.Info => 2, _ => 3 })
            .ToList();

        var docs = new List<ReportDocument>();
        foreach (var c in checklist.Where(c => c.ClaimType == claim.ClaimType).OrderByDescending(c => c.IsMandatory).ThenBy(c => c.DocTypeId))
        {
            var uploaded = claim.Documents.Where(d => d.DocTypeId == c.DocTypeId).ToList();
            var requirement = c.IsMandatory ? "Mandatory" : "Optional";
            if (uploaded.Count == 0) docs.Add(new ReportDocument(c.DocumentType!.Name, requirement, false, null, null, null));
            docs.AddRange(uploaded.Select(d => new ReportDocument(c.DocumentType!.Name, requirement, true, d.OriginalFileName, d.QualityStatus, d.Remarks)));
        }
        docs.AddRange(claim.Documents.Where(d => checklist.All(c => c.ClaimType != claim.ClaimType || c.DocTypeId != d.DocTypeId))
            .Select(d => new ReportDocument(d.DocumentType?.Name ?? "Other", "Additional", true, d.OriginalFileName, d.QualityStatus, d.Remarks)));

        var assessed = claim.LastAssessedOn.HasValue;
        var lines = claim.BillItems.OrderBy(b => b.CategoryId).ThenBy(b => b.BillItemId)
            .Select(b => new ReportLine(b.Category?.Name ?? "", b.Description, b.BilledAmount,
                assessed ? b.PayableAmount : 0m, assessed ? b.DeductedAmount : 0m, assessed ? b.DeductionReason : null))
            .ToList();

        return new ReadinessReport
        {
            ClaimNumber = claim.ClaimNumber,
            PolicyNumber = claim.Policy!.PolicyNumber,
            PlanName = claim.Policy.Plan?.PlanName ?? "",
            MemberName = claim.Member!.FullName,
            Relationship = claim.Member.Relationship.ToString(),
            Hospital = $"{claim.Hospital!.Name}, {claim.Hospital.City}",
            Diagnosis = $"{claim.Disease!.Name} ({claim.Disease.Icd10Code})",
            ClaimType = claim.ClaimType,
            AdmissionDate = claim.AdmissionDate,
            DischargeDate = claim.DischargeDate,
            Status = claim.Status,
            AssessedOn = claim.LastAssessedOn,
            Eligibility = claim.EligibilityResult,
            Score = claim.LikelihoodScore,
            Band = claim.ScoreBand,
            Rules = rules,
            Documents = docs,
            Lines = lines,
            ClaimLevelSteps = results.Where(r => r.Severity == RuleSeverity.Info && r.RuleName.StartsWith("Payout.", StringComparison.Ordinal) && r.RuleName != RuleNames.RoomTip)
                .Select(r => r.Message).ToList(),
            ActionItems = results.Where(r => !r.Passed && r.Severity != RuleSeverity.Info)
                .OrderBy(r => r.Severity == RuleSeverity.Block ? 0 : RuleNames.IsFixable(r.RuleName) ? 1 : 2)
                .Select(r => ActionFor(r)).ToList(),
            RoomTip = results.FirstOrDefault(r => r.RuleName == RuleNames.RoomTip)?.Message,
            BillTotal = claim.EnteredBillTotal,
            InsurerPays = claim.EstimatedPayable,
            CustomerPays = claim.CustomerPays,
            ApprovedAmount = claim.ApprovedAmount
        };
    }

    private static string ActionFor(RuleEvaluationResult r)
    {
        if (r.Severity == RuleSeverity.Block) return "Not claimable: " + r.Message;
        if (r.RuleName.StartsWith(RuleNames.DocumentsMissingPrefix, StringComparison.Ordinal)) return "Upload: " + r.Message.Replace("Mandatory document missing: ", "").TrimEnd('.');
        if (r.RuleName.StartsWith(RuleNames.DocumentsQualityPrefix, StringComparison.Ordinal)) return "Re-upload a clearer copy – " + r.Message;
        if (RuleNames.IsFixable(r.RuleName)) return "Correct the claim details – " + r.Message;
        return "For information (cannot be fixed, may reduce the score) – " + r.Message;
    }
}
