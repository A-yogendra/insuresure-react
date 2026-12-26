using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Core.Rules;
using InsureSure.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Infrastructure.Services;

public sealed class ClaimDecisionService : IClaimDecisionService
{
    private readonly AppDbContext _db;
    private readonly IClaimWorkflowService _workflow;
    private readonly IPolicyService _policies;

    public ClaimDecisionService(AppDbContext db, IClaimWorkflowService workflow, IPolicyService policies)
    {
        _db = db;
        _workflow = workflow;
        _policies = policies;
    }

    public async Task OpenAsync(int claimId, string officerId)
    {
        var claim = await _db.Claims.FirstOrDefaultAsync(c => c.ClaimId == claimId) ?? throw new ClaimActionException("Claim not found.");
        if (claim.Status != ClaimStatus.Submitted) return;
        _workflow.ChangeStatus(claim, ClaimStatus.UnderReview, officerId, "Opened by officer");
        claim.AssignedOfficerId ??= officerId;
        Audit(officerId, "Open", claim, "Submitted → UnderReview");
        await _db.SaveChangesAsync();
    }

    public async Task AssignToSelfAsync(int claimId, string officerId)
    {
        var claim = await _db.Claims.FirstOrDefaultAsync(c => c.ClaimId == claimId) ?? throw new ClaimActionException("Claim not found.");
        if (!DecisionRules.IsReviewable(claim.Status)) throw new ClaimActionException("Only Submitted or Under Review claims can be assigned.");
        claim.AssignedOfficerId = officerId;
        Audit(officerId, "Assign", claim, "Assigned to self");
        await _db.SaveChangesAsync();
    }

    public async Task DecideAsync(int claimId, string officerId, ClaimStatus decision, decimal? approvedAmount, string remarks)
    {
        var claim = await _db.Claims.FirstOrDefaultAsync(c => c.ClaimId == claimId) ?? throw new ClaimActionException("Claim not found.");
        var remaining = await _policies.GetRemainingSumInsuredAsync(claim.PolicyId, claim.ClaimId);
        var amount = approvedAmount.HasValue ? decimal.Round(approvedAmount.Value, 2) : (decimal?)null;
        var errors = DecisionRules.Validate(claim.Status, decision, amount, remarks, claim.ClaimedAmount, remaining);
        if (errors.Count > 0) throw new DecisionValidationException(errors);

        claim.ApprovedAmount = decision == ClaimStatus.Rejected ? null : amount;
        claim.AssignedOfficerId ??= officerId;
        var detail = decision == ClaimStatus.Rejected ? remarks.Trim() : $"₹{RoomTip.Money(amount!.Value)} – {remarks.Trim()}";
        _workflow.ChangeStatus(claim, decision, officerId, detail.Length > 500 ? detail[..500] : detail);
        Audit(officerId, "Decide", claim, $"{decision}; amount {amount?.ToString("0.00") ?? "-"}; {remarks.Trim()}");
        await _db.SaveChangesAsync();
    }

    private void Audit(string userId, string action, Claim claim, string details) => _db.AuditLogs.Add(new AuditLog
    {
        UserId = userId, Action = action, EntityName = nameof(Claim), EntityId = claim.ClaimId.ToString(), Timestamp = DateTime.Now,
        Details = details.Length > 1000 ? details[..1000] : details
    });
}
