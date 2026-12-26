using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;

namespace InsureSure.Core.Rules;

/// <summary>Section 7.3: missing documents, document quality (status already computed), consistency, late submission.</summary>
public sealed class DocumentCheckService : IDocumentCheckService
{
    public IReadOnlyList<RuleResult> Evaluate(ClaimAssessmentContext ctx)
    {
        var results = new List<RuleResult>();
        var s = ctx.Settings;
        var claim = ctx.Claim;
        var tol = s.AmountTolerance;

        // ---- Missing mandatory documents (one warning per document) ----
        var uploadedTypes = ctx.Documents.Select(d => d.DocTypeId).ToHashSet();
        var missing = ctx.Checklist.Where(c => c.ClaimType == claim.ClaimType && c.IsMandatory && !uploadedTypes.Contains(c.DocTypeId)).ToList();
        foreach (var m in missing)
        {
            var name = m.DocumentType?.Name ?? $"Document type {m.DocTypeId}";
            results.Add(RuleResult.Warn($"{RuleNames.DocumentsMissingPrefix}: {name}", s.MissingDocPenalty, $"Mandatory document missing: {name}."));
        }
        if (missing.Count == 0)
            results.Add(RuleResult.Pass(RuleNames.DocumentsComplete, RuleSeverity.Warning, "All mandatory documents are uploaded."));

        // ---- Image quality (each Poor document) ----
        var poor = ctx.Documents.Where(d => d.QualityStatus == QualityStatus.Poor).ToList();
        foreach (var d in poor)
        {
            var name = d.DocumentType?.Name ?? d.OriginalFileName;
            results.Add(RuleResult.Warn($"{RuleNames.DocumentsQualityPrefix}: {name}", s.PoorQualityPenalty,
                $"Poor quality document: {name} ({d.OriginalFileName}){(string.IsNullOrEmpty(d.Remarks) ? "" : " – " + d.Remarks.TrimEnd('.'))}. Upload a clearer copy."));
        }
        if (poor.Count == 0 && ctx.Documents.Count > 0)
            results.Add(RuleResult.Pass(RuleNames.DocumentsQualityOk, RuleSeverity.Warning,
                ctx.Documents.Any(d => d.QualityStatus == QualityStatus.NotChecked)
                    ? "No poor-quality documents found (some documents were not image-checked)."
                    : "All documents passed the image quality checks."));

        // ---- Consistency checks ----
        var lineTotal = claim.BillItems.Sum(b => b.BilledAmount);
        results.Add(Check(RuleNames.LineItemsTotal, Math.Abs(lineTotal - claim.EnteredBillTotal) <= tol, s.ConsistencyPenalty,
            $"Bill line items add up to the final bill total (₹{Money(lineTotal)}).",
            $"Bill line items add up to ₹{Money(lineTotal)} but the final bill total is ₹{Money(claim.EnteredBillTotal)}."));

        results.Add(Check(RuleNames.ReceiptsTotal, Math.Abs(claim.EnteredReceiptsTotal - claim.EnteredBillTotal) <= tol, s.ConsistencyPenalty,
            "Payment receipts match the final bill total.",
            $"Payment receipts total ₹{Money(claim.EnteredReceiptsTotal)} does not match the final bill total ₹{Money(claim.EnteredBillTotal)}."));

        results.Add(Check(RuleNames.ClaimedAmount, claim.ClaimedAmount <= claim.EnteredBillTotal + tol, s.ConsistencyPenalty,
            "Claimed amount does not exceed the final bill.",
            $"Claimed amount ₹{Money(claim.ClaimedAmount)} is more than the final bill total ₹{Money(claim.EnteredBillTotal)}."));

        var firstDay = DateOnly.FromDateTime(claim.AdmissionDate);
        var lastDay = DateOnly.FromDateTime(claim.DischargeDate).AddDays(s.PostDischargeBillDays);
        var outOfRange = claim.BillItems.Where(b => b.BillDate < firstDay || b.BillDate > lastDay).ToList();
        results.Add(Check(RuleNames.BillDates, outOfRange.Count == 0, s.ConsistencyPenalty,
            "All bill dates fall within the hospital stay.",
            $"{outOfRange.Count} bill line(s) are dated outside the stay ({firstDay:dd MMM yyyy} – {lastDay:dd MMM yyyy}): {string.Join(", ", outOfRange.Select(b => b.Description))}."));

        var roomRows = claim.BillItems.Where(b => b.Category!.IsRoomOrIcu).ToList();
        if (roomRows.Count > 0)
        {
            var badRows = roomRows.Where(b => b.Days is null or <= 0 || b.RatePerDay is null or <= 0 ||
                                              Math.Abs(b.Days.Value * b.RatePerDay.Value - b.BilledAmount) > tol).ToList();
            results.Add(Check(RuleNames.RoomAmounts, badRows.Count == 0, s.ConsistencyPenalty,
                "Room/ICU lines: days × rate equals the billed amount.",
                $"Room/ICU line(s) where days × rate does not equal the billed amount: {string.Join(", ", badRows.Select(b => b.Description))}."));

            var stayDays = Math.Max(1, (claim.DischargeDate.Date - claim.AdmissionDate.Date).Days);
            var roomDays = roomRows.Sum(b => b.Days ?? 0);
            results.Add(Check(RuleNames.RoomDaysWithinStay, roomDays <= stayDays, s.ConsistencyPenalty,
                $"Room + ICU days ({roomDays}) are within the stay length ({stayDays} day(s)).",
                $"Room + ICU days ({roomDays}) exceed the stay length ({stayDays} day(s))."));
        }

        // ---- Late submission (soft flag) ----
        var daysSinceDischarge = (ctx.Now.Date - claim.DischargeDate.Date).Days;
        results.Add(daysSinceDischarge > s.SubmissionDeadlineDays
            ? RuleResult.Warn(RuleNames.LateSubmission, s.LateSubmissionPenalty,
                $"Submitted {daysSinceDischarge} days after discharge (deadline {s.SubmissionDeadlineDays} days). Insurers may still accept genuine delays – keep a note of the reason.")
            : RuleResult.Pass(RuleNames.LateSubmission, RuleSeverity.Warning,
                $"Within the {s.SubmissionDeadlineDays}-day submission window ({Math.Max(0, daysSinceDischarge)} days since discharge)."));

        return results;
    }

    private static RuleResult Check(string rule, bool ok, int penalty, string passMessage, string failMessage) =>
        ok ? RuleResult.Pass(rule, RuleSeverity.Warning, passMessage) : RuleResult.Warn(rule, penalty, failMessage);

    private static string Money(decimal v) => RoomTip.Money(v);
}
