using InsureSure.Core.Enums;

namespace InsureSure.Core.Rules;

/// <summary>Outcome of one rule check. Penalties are negative; Passed and Info results have ScoreImpact = 0.</summary>
public sealed record RuleResult(string RuleName, bool Passed, RuleSeverity Severity, int ScoreImpact, string Message)
{
    public static RuleResult Pass(string rule, RuleSeverity severity, string message) => new(rule, true, severity, 0, message);
    public static RuleResult Block(string rule, string message) => new(rule, false, RuleSeverity.Block, 0, message);
    public static RuleResult Warn(string rule, int penalty, string message) => new(rule, false, RuleSeverity.Warning, penalty, message);
    public static RuleResult Info(string rule, string message) => new(rule, true, RuleSeverity.Info, 0, message);

    public bool IsFailedBlock => !Passed && Severity == RuleSeverity.Block;
    public bool IsFailedWarning => !Passed && Severity == RuleSeverity.Warning;
}

/// <summary>Rule names. Prefixes drive fixability (Section 7.6).</summary>
public static class RuleNames
{
    public const string PolicyCover = "Policy.CoverOnAdmission";
    public const string PolicyMember = "Policy.MemberCovered";
    public const string PolicySumInsured = "Policy.SumInsuredAvailable";

    public const string InitialWaiting = "Eligibility.InitialWaiting";
    public const string SpecificWaiting = "Eligibility.SpecificDiseaseWaiting";
    public const string PedWaiting = "Eligibility.PreExistingDiseaseWaiting";
    public const string PermanentExclusion = "Eligibility.PermanentExclusion";
    public const string MinimumStay = "Eligibility.MinimumStay";
    public const string DatesValid = "Eligibility.DatesValid";
    public const string AccidentDiagnosis = "Eligibility.AccidentDiagnosis";
    public const string Moratorium = "Eligibility.Moratorium";
    public const string PedRecentClaim = "Eligibility.PedRecentClaim";

    public const string DocumentsMissingPrefix = "Documents.Missing";
    public const string DocumentsQualityPrefix = "Documents.Quality";
    public const string DocumentsComplete = "Documents.Complete";
    public const string DocumentsQualityOk = "Documents.QualityOk";

    public const string LineItemsTotal = "Consistency.LineItemsTotal";
    public const string ReceiptsTotal = "Consistency.ReceiptsTotal";
    public const string ClaimedAmount = "Consistency.ClaimedAmount";
    public const string BillDates = "Consistency.BillDates";
    public const string RoomAmounts = "Consistency.RoomDaysTimesRate";
    public const string RoomDaysWithinStay = "Consistency.RoomDaysWithinStay";

    public const string LateSubmission = "Submission.Late";

    public const string PayoutSubtotal = "Payout.Subtotal";
    public const string PayoutSubLimit = "Payout.SubLimit";
    public const string PayoutDeductible = "Payout.Deductible";
    public const string PayoutCoPay = "Payout.CoPay";
    public const string PayoutSiCap = "Payout.SumInsuredCap";
    public const string PayoutEstimate = "Payout.Estimate";
    public const string RoomTip = "Payout.RoomTip";

    /// <summary>
    /// Fixable warnings put a claim into ActionRequired: missing/poor documents, failed consistency checks and an accident claim
    /// without an injury code. Late submission, SI cap and the recent-PED flag are not fixable.
    /// </summary>
    public static bool IsFixable(string ruleName) =>
        ruleName.StartsWith("Documents.", StringComparison.Ordinal) ||
        ruleName.StartsWith("Consistency.", StringComparison.Ordinal) ||
        ruleName == AccidentDiagnosis;
}
