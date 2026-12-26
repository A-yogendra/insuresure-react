using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Core.Rules;
using InsureSure.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Infrastructure.Services;

public sealed class ClaimReadinessService : IClaimReadinessService
{
    private readonly AppDbContext _db;
    private readonly IClaimAssessmentService _assessment;
    private readonly IClaimWorkflowService _workflow;
    private readonly IPolicyService _policies;
    private readonly IRuleSettingsProvider _settings;
    private readonly IDocumentQualityRefresher? _quality;
    private readonly Func<DateTime> _clock;

    public ClaimReadinessService(AppDbContext db, IClaimAssessmentService assessment, IClaimWorkflowService workflow, IPolicyService policies,
        IRuleSettingsProvider settings, IDocumentQualityRefresher? quality = null)
        : this(db, assessment, workflow, policies, settings, quality, () => DateTime.Now) { }

    public ClaimReadinessService(AppDbContext db, IClaimAssessmentService assessment, IClaimWorkflowService workflow, IPolicyService policies,
        IRuleSettingsProvider settings, IDocumentQualityRefresher? quality, Func<DateTime> clock)
    {
        _db = db;
        _assessment = assessment;
        _workflow = workflow;
        _policies = policies;
        _settings = settings;
        _quality = quality;
        _clock = clock;
    }

    public async Task<ClaimAssessment> CheckReadinessAsync(int claimId, string userId)
    {
        var claim = await _db.Claims
            .Include(c => c.Policy)
            .Include(c => c.Member)
            .Include(c => c.BillItems).ThenInclude(b => b.Category)
            .Include(c => c.Documents).ThenInclude(d => d.DocumentType)
            .Include(c => c.RuleResults)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.ClaimId == claimId) ?? throw new ClaimActionException("Claim not found.");
        if (!ClaimStates.IsEditable(claim.Status))
            throw new ClaimActionException($"A {claim.Status} claim can no longer be re-checked.");

        var customerId = claim.Policy!.CustomerId;
        await _policies.RefreshStatusesAsync(customerId); // lazy Expired / Lapsed

        // Link the claim to the policy-year row covering the admission date (same person, by name + DOB).
        var covering = await _workflow.ResolveCoveringPolicyAsync(customerId, claim.Member!, claim.AdmissionDate);
        if (covering is { } c && (c.Policy.PolicyId != claim.PolicyId || c.Member.MemberId != claim.MemberId))
        {
            claim.PolicyId = c.Policy.PolicyId;
            claim.MemberId = c.Member.MemberId;
            await _db.SaveChangesAsync();
        }

        // Documents uploaded without an image check (e.g. seeded, or checks were switched off) are checked now.
        if (_quality != null) await _quality.RefreshAsync(claim.Documents.Where(d => d.QualityStatus == QualityStatus.NotChecked));

        var ctx = await BuildContextAsync(claim);
        var assessment = _assessment.Assess(ctx);
        Persist(claim, assessment, userId);
        await _db.SaveChangesAsync();
        return assessment;
    }

    private async Task<ClaimAssessmentContext> BuildContextAsync(Claim claim)
    {
        var policy = await _db.Policies.Include(p => p.Plan).FirstAsync(p => p.PolicyId == claim.PolicyId);
        var member = await _db.PolicyMembers.Include(m => m.Conditions).FirstAsync(m => m.MemberId == claim.MemberId);
        var disease = await _db.Diseases.FirstAsync(d => d.DiseaseId == claim.DiseaseId);
        var customerPolicies = await _db.Policies.Include(p => p.Members).Where(p => p.CustomerId == policy.CustomerId).ToListAsync();
        var policyIds = customerPolicies.Select(p => p.PolicyId).ToList();
        var approved = await _db.Claims
            .Where(x => policyIds.Contains(x.PolicyId) && x.ClaimId != claim.ClaimId &&
                        (x.Status == ClaimStatus.Approved || x.Status == ClaimStatus.PartiallyApproved) && x.ApprovedAmount != null)
            .GroupBy(x => x.PolicyId)
            .Select(g => new { g.Key, Total = g.Sum(x => x.ApprovedAmount!.Value) })
            .ToDictionaryAsync(x => x.Key, x => x.Total);

        return new ClaimAssessmentContext
        {
            Now = _clock(),
            Settings = await _settings.GetAsync(),
            Claim = claim,
            Member = member,
            Disease = disease,
            Plan = policy.Plan!,
            ClaimPolicy = policy,
            CustomerPolicies = customerPolicies,
            ApprovedTotalsByPolicy = approved,
            PlanDiseaseRule = await _db.PlanDiseaseRules.FirstOrDefaultAsync(r => r.PlanId == policy.PlanId && r.DiseaseId == disease.DiseaseId),
            Exclusion = await _db.PermanentExclusions.FirstOrDefaultAsync(e => e.DiseaseId == disease.DiseaseId),
            Checklist = await _db.ClaimChecklist.Include(c => c.DocumentType).Where(c => c.ClaimType == claim.ClaimType).ToListAsync(),
            Documents = claim.Documents.ToList()
        };
    }

    private void Persist(Claim claim, ClaimAssessment a, string userId)
    {
        var now = _clock();
        _db.RuleEvaluationResults.RemoveRange(claim.RuleResults);
        foreach (var r in a.Results)
        {
            _db.RuleEvaluationResults.Add(new RuleEvaluationResult
            {
                ClaimId = claim.ClaimId, RuleName = Truncate(r.RuleName, 100), Passed = r.Passed, Severity = r.Severity,
                ScoreImpact = r.ScoreImpact, Message = Truncate(r.Message, 500), EvaluatedOn = now
            });
        }

        var lines = a.Payout.Lines.ToDictionary(l => l.Key);
        foreach (var item in claim.BillItems)
        {
            if (!lines.TryGetValue(item.BillItemId, out var l)) continue;
            item.PayableAmount = l.Payable;
            item.DeductedAmount = l.Deducted;
            item.DeductionReason = l.Reason;
        }

        claim.EligibilityResult = a.Score.Eligibility;
        claim.LikelihoodScore = a.Score.Score;
        claim.ScoreBand = a.Score.Band;
        claim.EstimatedPayable = a.Payout.EstimatedPayable;
        claim.CustomerPays = a.Payout.CustomerPays;
        claim.LastAssessedOn = now;
        _workflow.ChangeStatus(claim, a.Status, userId, $"Readiness check: score {a.Score.Score} ({a.Score.Band}), {a.Score.Eligibility}");
    }

    public async Task SubmitAsync(int claimId, string userId)
    {
        var claim = await _db.Claims.FirstOrDefaultAsync(c => c.ClaimId == claimId) ?? throw new ClaimActionException("Claim not found.");
        if (claim.Status != ClaimStatus.Ready)
            throw new ClaimActionException("Only a Ready claim can be submitted. Run the readiness check and fix the action items first.");
        claim.SubmittedOn = _clock();
        _workflow.ChangeStatus(claim, ClaimStatus.Submitted, userId, "Submitted by customer");
        await _db.SaveChangesAsync();
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}

/// <summary>Runs the image quality check for documents that have not been checked yet (implemented in Milestone 6).</summary>
public interface IDocumentQualityRefresher
{
    Task RefreshAsync(IEnumerable<ClaimDocument> documents);
}
