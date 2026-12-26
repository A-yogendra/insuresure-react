using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;

namespace InsureSure.Core.Rules;

/// <summary>Sections 7.5 (likelihood score) and 7.6 (status).</summary>
public sealed class ScoreService : IScoreService
{
    public ScoreResult Compute(IReadOnlyList<RuleResult> results, RuleSettingsSnapshot settings)
    {
        if (results.Any(r => r.IsFailedBlock))
            return new ScoreResult(0, ScoreBand.NotEligible, EligibilityResult.NotEligible);

        var raw = 100 + results.Sum(r => r.ScoreImpact);
        var score = Math.Clamp(raw, 0, settings.MaxScore);
        var band = score >= settings.HighScoreMin ? ScoreBand.High
                 : score >= settings.MediumScoreMin ? ScoreBand.Medium
                 : ScoreBand.Low;
        var eligibility = results.Any(r => r.RuleName == RuleNames.PedRecentClaim && !r.Passed)
            ? EligibilityResult.NeedsReview
            : EligibilityResult.Eligible;
        return new ScoreResult(score, band, eligibility);
    }

    public ClaimStatus DeriveStatus(IReadOnlyList<RuleResult> results)
    {
        if (results.Any(r => r.IsFailedBlock)) return ClaimStatus.NotEligible;
        if (results.Any(r => r.IsFailedWarning && RuleNames.IsFixable(r.RuleName))) return ClaimStatus.ActionRequired;
        return ClaimStatus.Ready;
    }
}
