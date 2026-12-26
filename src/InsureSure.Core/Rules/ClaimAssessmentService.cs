using InsureSure.Core.Interfaces;

namespace InsureSure.Core.Rules;

/// <summary>Runs the Section 7 steps in order: eligibility → documents → payout → score → status.</summary>
public sealed class ClaimAssessmentService : IClaimAssessmentService
{
    private readonly IEligibilityService _eligibility;
    private readonly IDocumentCheckService _documents;
    private readonly IPayoutService _payout;
    private readonly IScoreService _score;

    public ClaimAssessmentService(IEligibilityService eligibility, IDocumentCheckService documents, IPayoutService payout, IScoreService score)
    {
        _eligibility = eligibility;
        _documents = documents;
        _payout = payout;
        _score = score;
    }

    /// <summary>Convenience constructor wiring the default pure engines.</summary>
    public ClaimAssessmentService() : this(new EligibilityService(), new DocumentCheckService(), new PayoutService(), new ScoreService()) { }

    public ClaimAssessment Assess(ClaimAssessmentContext ctx)
    {
        var eligibility = _eligibility.Evaluate(ctx);
        var documents = _documents.Evaluate(ctx);
        var payout = _payout.Calculate(ctx, eligibility.Verification);

        var all = new List<RuleResult>();
        all.AddRange(eligibility.Results);
        all.AddRange(documents);

        var blocked = all.Any(r => r.IsFailedBlock);
        if (blocked)
        {
            // Not eligible: nothing is payable; keep the line-level breakdown for information.
            payout = payout with
            {
                EstimatedPayable = 0m,
                CustomerPays = ctx.Claim.EnteredBillTotal,
                RoomTip = null,
                Results = new[] { RuleResult.Info(RuleNames.PayoutEstimate, "Not eligible – no payout is estimated. The line breakdown is shown for information only.") }
            };
        }
        all.AddRange(payout.Results);

        var score = _score.Compute(all, ctx.Settings);
        var status = _score.DeriveStatus(all);
        return new ClaimAssessment(all, eligibility.Verification, payout, score, status);
    }
}
