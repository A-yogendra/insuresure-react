using InsureSure.Core.Enums;
using InsureSure.Core.Rules;

namespace InsureSure.Core.Interfaces;

/// <summary>Section 7.1 + 7.2.</summary>
public interface IEligibilityService
{
    EligibilityEvaluation Evaluate(ClaimAssessmentContext ctx);
}

/// <summary>Section 7.3 (missing documents, quality status, consistency, late submission).</summary>
public interface IDocumentCheckService
{
    IReadOnlyList<RuleResult> Evaluate(ClaimAssessmentContext ctx);
}

/// <summary>Section 7.4.</summary>
public interface IPayoutService
{
    PayoutResult Calculate(ClaimAssessmentContext ctx, PolicyVerification verification);
    PayoutResult Calculate(PayoutInput input);
}

public sealed record ScoreResult(int Score, ScoreBand Band, EligibilityResult Eligibility);

/// <summary>Section 7.5.</summary>
public interface IScoreService
{
    ScoreResult Compute(IReadOnlyList<RuleResult> results, RuleSettingsSnapshot settings);

    /// <summary>Section 7.6 – status derived separately from the score.</summary>
    ClaimStatus DeriveStatus(IReadOnlyList<RuleResult> results);
}

public sealed record ClaimAssessment(
    IReadOnlyList<RuleResult> Results,
    PolicyVerification Verification,
    PayoutResult Payout,
    ScoreResult Score,
    ClaimStatus Status);

/// <summary>Runs eligibility → documents → payout → score → status, in that order.</summary>
public interface IClaimAssessmentService
{
    ClaimAssessment Assess(ClaimAssessmentContext ctx);
}
